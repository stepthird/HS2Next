// The test plugin of the row ClothCheck.player (CC0-1.0). What a command cannot see, by a Stopwatch on the player's main thread and by the app's own classes:
//   clothplayer.frames  the frame cap: vsync count and target frame rate
//   clothplayer.burst   whether the cloth kernel's jobs run as compiled code: BurstCompiler.IsEnabled, the kernel's probe job's managed flag (0 = compiled) and its
//                       control's (a job without the compile attribute: 1), what ClothPart reports (cloth.status.burst), and whether Burst was switched off on the command line
//   clothplayer.idle    a scene with no cloth: the cloth part's calls of a frame (Apply, LateApply), time and heap, with a known allocation as control; that the part is inactive
//                       and no character has a cloth or jump stage; since Phase 7.4a also the main thread's allocations over those calls counted by
//                       the profiler's recorder (Tests/ProbeKit, a development player; "allocs", "allocsNothing", "allocsSelfTest"), measured after the rest
//   clothplayer.allocframes the main thread's allocations per real frame (Tests/ProbeKit): start (with a control of n arrays a frame) and read
//   clothplayer.jump    a character without cloth: PhysicsJumps.ResetNow against the same stage resets called directly (the extra cost of a jump), in alternating rounds
//   clothplayer.live    a live instance: ClothChara.StepLive over frames of 1/60 s with the scene paused (one frame of substeps each): time, substeps
//   clothplayer.port    an instance's vertex port write (ClothInstance.WritePort) with the skin read now
//   clothplayer.bytes   each instance's native bytes and particles, the character's body field
//   clothplayer.skin    an instance's bones now (the renderer's bones, localToWorldMatrix) and given particles' bone indices and weights (EY4p's Present)
//   clothplayer.ends.*  listen / take: at each ICloth.Settled event (on the main thread, before the instance is built again with its new drape) the frame,
//                       the thread, the instance's identity (its kernel object, the drape it was built with) and its particles: the solver's end (EY4p)
// Times are of the calls themselves; nothing here is part of a scene and nothing is saved.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2Next.Api.Bridge;
using HS2Next.Api.Plugins;
using HS2Next.App;
using HS2Next.ClothKernel;
using HS2Next.Motion.DynamicBones;
using HS2Next.Scenes.Runtime;
using UnityEngine;

namespace Stp3.Test.ClothPlayerProbe
{
    public sealed class ClothPlayerProbePlugin : IPlugin
    {
        const float Dt = 1f / 60f;
        const string BurstOffArgument = "--burst-disable-compilation";

        static SceneRuntime Rt => AppCore.Current.Runtime;
        static ClothPart Part => Rt.GetPart<ClothPart>() ?? throw new InvalidOperationException("no cloth part in this runtime");

        static double Round(double v) => Math.Round(v, 5);
        static double Ms(Stopwatch sw) => sw.Elapsed.TotalMilliseconds;

        static Dictionary<string, object> Row(List<double> v)
        {
            if (v.Count == 0) return new Dictionary<string, object> { ["n"] = 0, ["median"] = 0.0, ["p95"] = 0.0, ["max"] = 0.0, ["first"] = 0.0 };
            var s = v.OrderBy(x => x).ToList();
            return new Dictionary<string, object>
            {
                ["n"] = v.Count, ["median"] = Round(s[s.Count / 2]), ["p95"] = Round(s[Math.Min(s.Count - 1, (int)(s.Count * .95))]), ["max"] = Round(s[s.Count - 1]), ["first"] = Round(v[0]),
                ["mean"] = Round(v.Average()),
            };
        }

        static double Median(List<double> v)
        {
            if (v.Count == 0) return 0;
            var s = v.OrderBy(x => x).ToList();
            return s[s.Count / 2];
        }

        public void Load(IPluginContext context)
        {
            var c = context.Commands;
            c.Register(new CommandSpec("clothplayer.frames", "The frame cap: vsync count and target frame rate.")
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
            c.Register(new CommandSpec("clothplayer.burst", "Whether the cloth kernel's jobs run as compiled code.").WithFlags(CommandFlags.ReadOnly), _ => Burst());
            c.Register(new CommandSpec("clothplayer.allocframes", "Allocations of the main thread per real frame: op start (capacity, control arrays a frame) or read.")
                    .Arg("op", ArgTypes.String, "start or read", required: true).Arg("capacity", ArgTypes.Int, "frames kept").Arg("control", ArgTypes.Int, "16-byte arrays a frame"),
                a => Stp3.Test.ProbeKit.ProbeAllocMeter.Frames(a.Args.Require<string>("op"), a.Args.Get("capacity", 600), a.Args.Get("control", 0)));
            c.Register(new CommandSpec("clothplayer.idle", "Times the cloth part's calls of a frame in a scene with no cloth.")
                .Arg("n", ArgTypes.Int, "frames").Arg("keys", ArgTypes.ArrayOf(ArgTypes.String), "characters whose stages are listed"),
                a => Idle(a.Args.Get("n", 200000), a.Args.Get("keys", new List<string>())));
            c.Register(new CommandSpec("clothplayer.jump", "PhysicsJumps.ResetNow on a character without cloth against the stage resets called directly.")
                .Arg("key", ArgTypes.String, "a character without cloth", required: true).Arg("n", ArgTypes.Int, "calls a round").Arg("rounds", ArgTypes.Int, "rounds"),
                a => Jump(a.Args.Require<string>("key"), a.Args.Get("n", 2000), a.Args.Get("rounds", 7)));
            c.Register(new CommandSpec("clothplayer.live", "ClothChara.StepLive over frames of 1/60 s (pause the scene first).")
                .Arg("key", ArgTypes.String, "a character with a live instance", required: true).Arg("part", ArgTypes.String, "the live part", required: true)
                .Arg("n", ArgTypes.Int, "frames").Arg("warm", ArgTypes.Int, "frames before"),
                a => Live(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("n", 120), a.Args.Get("warm", 30)));
            c.Register(new CommandSpec("clothplayer.port", "Times an instance's vertex port write with the skin read now.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("part", ArgTypes.String, "the part", required: true).Arg("n", ArgTypes.Int, "writes"),
                a => Port(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("n", 200)));
            c.Register(new CommandSpec("clothplayer.bytes", "Each cloth instance's native bytes and particles, and the character's body field.")
                .Arg("key", ArgTypes.String, "a character", required: true).WithFlags(CommandFlags.ReadOnly), a => Bytes(a.Args.Require<string>("key")));
            c.Register(new CommandSpec("clothplayer.skin", "An instance's bones now (the renderer's bones, localToWorldMatrix) and, for the given particles, their bone indices and weights.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("part", ArgTypes.String, "the part", required: true)
                .Arg("renderer", ArgTypes.String, "the renderer (default: the part's largest instance)")
                .Arg("particles", ArgTypes.ArrayOf(ArgTypes.Int), "particles whose bones and weights are listed").WithFlags(CommandFlags.ReadOnly),
                a => Skin(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("particles", new List<int>())));
            c.Register(new CommandSpec("clothplayer.ends.listen", "From now on, at each ICloth.Settled event: the frame, the thread, the instance's identity and its particles' positions.")
                .Arg("renderer", ArgTypes.String, "the renderer whose instance is copied", required: true),
                a => EndsListen(context, a.Args.Require<string>("renderer")));
            c.Register(new CommandSpec("clothplayer.ends.take", "The events recorded since the last take, oldest first (then cleared)."), _ => EndsTake());
        }

        public void Unload()
        {
            var cloth = endsListening ? HS2Next.Api.Unity.PluginContextUnity.Unity(endsContext)?.Cloth : null;
            if (cloth != null) cloth.Settled -= OnEnd;
            endsListening = false;
        }

        // ------------------------------------------------------------ Burst

        static object Burst()
        {
            bool compiler = Unity.Burst.BurstCompiler.IsEnabled;
            int probe = ClothBurst.ProbeManaged();
            int control = ClothBurst.ProbeManagedControl();
            return new Dictionary<string, object>
            {
                ["burstCompiler"] = compiler, ["probeManaged"] = probe, ["controlManaged"] = control, ["kernelEnabled"] = ClothBurst.Enabled,
                ["partBurst"] = ClothPart.BurstEnabled, ["switchedOff"] = Environment.GetCommandLineArgs().Contains(BurstOffArgument),
            };
        }

        // ------------------------------------------------------------ no cloth

        static int ClothStages(IEnumerable<string> keys)
        {
            int n = 0;
            foreach (var k in keys)
            {
                var r = Rt.FindChara(k);
                if (r == null || !r.Motion) continue;
                foreach (var s in r.Motion.Stages)
                    if (s.Name != null && (s.Name.StartsWith("cloth.", StringComparison.Ordinal) || s.Name.StartsWith("jumps.", StringComparison.Ordinal))) n++;
            }
            return n;
        }

        static object Idle(int n, List<string> keys)
        {
            var part = Part;
            if (part.Active || part.CharaCount > 0) throw new InvalidOperationException("the cloth part holds something in this scene");
            for (int i = 0; i < 2000; i++) { part.Apply(); part.LateApply(); }
            // Mono's allocation counter of a thread reads 0 in a player: the heap's use, against a control of one small array a frame
            long a0 = GC.GetTotalMemory(false);
            int g0 = GC.CollectionCount(0);
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++) { part.Apply(); part.LateApply(); }
            double ms = Ms(sw);
            long alloc = GC.GetTotalMemory(false) - a0;
            int collections = GC.CollectionCount(0) - g0;
            sw.Restart();
            for (int i = 0; i < n; i++) { }
            double nothing = Ms(sw);
            a0 = GC.GetTotalMemory(false);
            g0 = GC.CollectionCount(0);
            byte[] made = null;
            for (int i = 0; i < n; i++) made = new byte[16];
            long control = GC.GetTotalMemory(false) - a0;
            int controlCollections = GC.CollectionCount(0) - g0;
            GC.KeepAlive(made);
            // the allocation counter (Tests/ProbeKit), after the numbers above so that their windows stay as they were
            int steps = Math.Min(n, 100000);
            Action<int> calls = i => { part.Apply(); part.LateApply(); };
            Action<int> none = i => { };
            var counted = Stp3.Test.ProbeKit.ProbeAllocMeter.Measure(steps, calls);
            var countedNothing = Stp3.Test.ProbeKit.ProbeAllocMeter.Measure(steps, none);
            return new Dictionary<string, object>
            {
                ["frames"] = n, ["usPerFrame"] = Round(ms * 1000.0 / n), ["bytes"] = alloc, ["collections"] = collections, ["emptyLoopUs"] = Round(nothing * 1000.0 / n),
                ["allocationControl"] = control, ["controlCollections"] = controlCollections, ["active"] = part.Active, ["charas"] = part.CharaCount,
                ["extraColliders"] = part.ExtraColliderCount, ["armedJumpStages"] = PhysicsJumps.ArmedStages(), ["clothStages"] = ClothStages(keys), ["keys"] = keys.Count,
                ["allocs"] = counted.Row(), ["allocsNothing"] = countedNothing.Row(), ["allocsSelfTest"] = Stp3.Test.ProbeKit.ProbeAllocMeter.SelfTest(steps).row,
                ["debugBuild"] = UnityEngine.Debug.isDebugBuild,
            };
        }

        static object Jump(string key, int n, int rounds)
        {
            var r = Rt.FindChara(key) ?? throw new InvalidOperationException("no built character " + key);
            if (Part.CharaState(key) != null) throw new InvalidOperationException(key + " has cloth state");
            var m = r.Motion;
            if (!m) throw new InvalidOperationException("no motion on " + key);
            var dbs = m.GetAll<DynamicBoneStage>().ToList();
            var busts = m.GetAll<BustStage>().ToList();
            void Direct()
            {
                foreach (var s in dbs) s.Reset();
                foreach (var b in busts) b.Reset();
            }
            long count0 = PhysicsJumps.Count(Rt);
            for (int i = 0; i < 200; i++) { PhysicsJumps.ResetNow(r, "probe", false); Direct(); }
            var viaRule = new List<double>();
            var direct = new List<double>();
            var sw = new Stopwatch();
            for (int k = 0; k < rounds; k++)
            {
                sw.Restart();
                for (int i = 0; i < n; i++) PhysicsJumps.ResetNow(r, "probe", false);
                viaRule.Add(Ms(sw) * 1000.0 / n);
                sw.Restart();
                for (int i = 0; i < n; i++) Direct();
                direct.Add(Ms(sw) * 1000.0 / n);
            }
            var diffs = viaRule.Zip(direct, (x, y) => x - y).ToList();
            return new Dictionary<string, object>
            {
                ["calls"] = n, ["rounds"] = rounds, ["viaRuleUs"] = viaRule.Select(Round).ToList(), ["directUs"] = direct.Select(Round).ToList(),
                ["viaRuleMedianUs"] = Round(Median(viaRule)), ["directMedianUs"] = Round(Median(direct)), ["extraMedianUs"] = Round(Median(diffs)),
                ["dynamicBoneStages"] = dbs.Count, ["bustStages"] = busts.Count, ["counted"] = PhysicsJumps.Count(Rt) - count0, ["clothStages"] = ClothStages(new[] { key }),
            };
        }

        // ------------------------------------------------------------ instances

        static ClothChara Chara(string key) => Part.CharaState(key) ?? throw new InvalidOperationException("no cloth state on " + key);

        static ClothInstance Instance(ClothChara c, string part)
        {
            var list = c.Instances.Where(i => string.Equals(i.Key.Part, part, StringComparison.Ordinal) && i.Sim != null).ToList();
            if (list.Count == 0) throw new InvalidOperationException("no instance of " + part);
            return list.OrderByDescending(i => i.Sim.Graph.ParticleCount).First();
        }

        static object Live(string key, string part, int n, int warm)
        {
            var c = Chara(key);
            var inst = Instance(c, part);
            if (!inst.IsLive) throw new InvalidOperationException(part + " is not live");
            long writes0 = inst.PortWrites, dropped0 = c.Dropped;
            for (int i = 0; i < warm; i++) c.StepLive(Dt);
            var times = new List<double>(n);
            var subs = new List<int>(n);
            var sw = new Stopwatch();
            for (int i = 0; i < n; i++)
            {
                sw.Restart();
                c.StepLive(Dt);
                times.Add(Ms(sw));
                subs.Add(c.LastSubsteps);
            }
            var row = Row(times);
            row["substepsLeast"] = subs.Count > 0 ? subs.Min() : 0;
            row["substepsMost"] = subs.Count > 0 ? subs.Max() : 0;
            row["particles"] = inst.Sim.Graph.ParticleCount;
            row["renderVertices"] = inst.Sim.Graph.RenderVertexCount;
            row["portWrites"] = inst.PortWrites - writes0;
            row["dropped"] = c.Dropped - dropped0;
            row["instances"] = c.Instances.Count;
            row["chains"] = c.Chains.Count;
            return row;
        }

        static object Port(string key, string part, int n)
        {
            var c = Chara(key);
            var inst = Instance(c, part);
            inst.ReadSkin();
            for (int i = 0; i < 10; i++) inst.WritePort(inst.Skin);
            var times = new List<double>(n);
            var sw = new Stopwatch();
            for (int i = 0; i < n; i++)
            {
                sw.Restart();
                inst.WritePort(inst.Skin);
                times.Add(Ms(sw));
            }
            var row = Row(times);
            row["renderVertices"] = inst.Sim.Graph.RenderVertexCount;
            row["particles"] = inst.Sim.Graph.ParticleCount;
            row["singular"] = inst.SingularLast;
            row["mode"] = inst.Mode;
            return row;
        }

        static object Bytes(string key)
        {
            var c = Chara(key);
            var rows = new List<object>();
            foreach (var i in c.Instances)
            {
                rows.Add(new Dictionary<string, object>
                {
                    ["part"] = i.Key.Part, ["renderer"] = i.Key.Renderer, ["mode"] = i.Mode, ["particles"] = i.Sim?.Graph.ParticleCount ?? 0,
                    ["renderVertices"] = i.Sim?.Graph.RenderVertexCount ?? 0, ["bytes"] = i.Bytes, ["simBytes"] = i.Sim?.Bytes ?? 0, ["graphBytes"] = i.Sim?.Graph.Bytes ?? 0,
                });
            }
            return new Dictionary<string, object>
            {
                ["instances"] = rows, ["fieldBytes"] = c.Field?.Bytes ?? 0, ["fieldVoxel"] = c.Field?.Voxel ?? 0f, ["fieldNodes"] = c.Field?.Nodes ?? 0, ["total"] = c.Bytes,
            };
        }

        // ------------------------------------------------------------ EY4p's Present (the lead's ruling 08:39): the bones the instance skins with

        static object Skin(string key, string part, string renderer, List<int> particles)
        {
            var inst = Find(Chara(key), part, renderer);
            var bones = inst.Smr ? inst.Smr.bones : Array.Empty<Transform>();
            var rows = new List<object>(bones.Length);
            foreach (var b in bones)
            {
                var m = b ? b.localToWorldMatrix : Matrix4x4.zero;
                var v = new double[16];
                for (int i = 0; i < 16; i++) v[i] = m[i];
                rows.Add(new Dictionary<string, object> { ["name"] = b ? b.name : null, ["m"] = v });
            }
            var g = inst.Sim.Graph;
            var ps = new List<object>();
            foreach (int p in particles)
            {
                if (p < 0 || p >= g.ParticleCount) continue;
                var bi = g.BoneIndex[p];
                var bw = g.BoneWeight[p];
                ps.Add(new Dictionary<string, object> { ["i"] = p, ["bones"] = new[] { bi.x, bi.y, bi.z, bi.w }, ["weights"] = new double[] { bw.x, bw.y, bw.z, bw.w } });
            }
            return new Dictionary<string, object> { ["renderer"] = inst.Key.Renderer, ["particleCount"] = g.ParticleCount, ["bones"] = rows, ["particles"] = ps };
        }

        static readonly System.Reflection.FieldInfo SigDrape = typeof(ClothInstance).GetField("sigDrape", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        static ClothInstance Find(ClothChara c, string part, string renderer) => string.IsNullOrEmpty(renderer) ? Instance(c, part)
            : c.Instances.FirstOrDefault(i => string.Equals(i.Key.Part, part, StringComparison.Ordinal) && string.Equals(i.Key.Renderer, renderer, StringComparison.Ordinal) && i.Sim != null)
              ?? throw new InvalidOperationException("no instance of " + part + " / " + renderer);

        // The instance's identity (its kernel object: a rebuild makes a new one; the drape it was built with) and its particles (Sim.State.X)
        static Dictionary<string, object> Identity(ClothInstance inst)
        {
            var row = new Dictionary<string, object>
            {
                ["sim"] = inst.Sim != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(inst.Sim) : 0, ["sigDrape"] = SigDrape?.GetValue(inst) as string,
                ["hasDrape"] = inst.HasDrape, ["settling"] = inst.Settling, ["mode"] = inst.Mode, ["frame"] = Time.frameCount,
            };
            if (inst.Sim != null)
            {
                var x = inst.Sim.State.X;
                var l = new List<double[]>(x.Length);
                for (int i = 0; i < x.Length; i++) l.Add(new double[] { x[i].x, x[i].y, x[i].z });
                row["x"] = l;
            }
            return row;
        }

        // ------------------------------------------------------------ EY4p (the lead's ruling 08:55): the solver's end, copied in the handler of ICloth.Settled
        // (raised on the main thread after the drape is stored and before the instance is built again with it: X is still the solver's end)
        static IPluginContext endsContext;
        static bool endsListening;
        static string endsRenderer;
        static int mainThread = -1;
        static readonly List<Dictionary<string, object>> Ends = new List<Dictionary<string, object>>();

        static object EndsListen(IPluginContext context, string renderer)
        {
            endsContext = context;
            endsRenderer = renderer;
            mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
            lock (Ends) Ends.Clear();
            if (!endsListening)
            {
                var cloth = HS2Next.Api.Unity.PluginContextUnity.Unity(context)?.Cloth ?? throw new InvalidOperationException("no cloth services");
                cloth.Settled += OnEnd;
                endsListening = true;
            }
            return new Dictionary<string, object> { ["listening"] = true, ["renderer"] = renderer, ["frame"] = Time.frameCount };
        }

        static void OnEnd(string nodeId, string part, bool settled)
        {
            int thread = System.Threading.Thread.CurrentThread.ManagedThreadId;
            var row = new Dictionary<string, object> { ["node"] = nodeId, ["part"] = part, ["settled"] = settled, ["thread"] = thread, ["mainThread"] = thread == mainThread };
            try
            {
                if (thread == mainThread)
                {
                    var c = Part.CharaState(nodeId);
                    var inst = c?.Instances.FirstOrDefault(i => string.Equals(i.Key.Part, part, StringComparison.Ordinal) && string.Equals(i.Key.Renderer, endsRenderer, StringComparison.Ordinal) && i.Sim != null);
                    if (inst != null) foreach (var kv in Identity(inst)) row[kv.Key] = kv.Value;
                    else row["error"] = "no instance of " + part + " / " + endsRenderer;
                }
                else row["error"] = "not on the main thread: nothing read";
            }
            catch (Exception e) { row["error"] = e.GetType().Name + ": " + e.Message; }
            lock (Ends) Ends.Add(row);
        }

        static object EndsTake()
        {
            List<Dictionary<string, object>> l;
            lock (Ends) { l = new List<Dictionary<string, object>>(Ends); Ends.Clear(); }
            return new Dictionary<string, object> { ["events"] = l, ["frame"] = Time.frameCount };
        }
    }
}
