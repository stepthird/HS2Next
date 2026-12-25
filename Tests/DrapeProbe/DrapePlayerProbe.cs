// The test plugin of the row DrapeCheck.player (CC0-1.0). What a command cannot see, by a Stopwatch on the player's main thread and by the app's own classes:
//   drapeplayer.frames     the frame cap: vsync count and target frame rate
//   drapeplayer.idle       a scene with no cloth: the cloth part's calls of a frame (Apply, LateApply), time and heap, with a known allocation as control (DW1, as 7.1's EW1)
//   drapeplayer.rec        the frame recorder (on / off) and drapeplayer.rec.take (the rows since the last take): per frame the main thread's time in the Update
//                          phase's scripts, in the LateUpdate phase's scripts (SceneRuntime.LateApply runs there: a session's steps and its port write), from the
//                          frame's first to its last player-loop system, the character's session (mode, steps, relaxing) and its field (state, bytes); with tool
//                          ticks on, the drape tool's own stroke frame function (its target pick and the brush) called inside the timed frame and, beside it,
//                          the tool's target pick alone (DW5's share)
//   drapeplayer.press      an interactive session through ClothPart.BeginSession (the call the tool's press makes); .release, .cancel
//   drapeplayer.bytes      the character's native bytes, its instances', its field's, the running session's own native arrays (by their fields), the masks'
//                          last coverage time, first readback time and textures
//   drapeplayer.cancelfield a bake of the character's field requested now and cancelled at the start of the next frame (DW13): the state read right after the
//                          cancel; the recorder's rows carry the field's bytes and Unity's total allocated memory (Profiler.GetTotalAllocatedMemoryLong) frame by frame
//   drapeplayer.timed      a command run in process (IPluginContext.Request) with a Stopwatch around it
//   drapeplayer.mosaic.*   DV1p (the lead's ruling): DV1's mosaic walk of Editor/MosaicTest_Drape.cs in the player with the probe's own cameras, images in memory
//                          only: setup, moment ((a) markers and the positive control; (b) the wide pass off against on: blocks and mixed cells on the group's grid),
//                          end, lowfront (the bottom's lowest front particle for the second drag); from 73f each moment also counts the wide mosaic's seeds
//                          itself on the pass's grid (MSeeds: MosaicTest_Seeds' rule) and the seeded pixels' cover and dilation
//   drapeplayer.ui.*       the Studio UI: setup (the layout, the character selected, the Drape panel, the view on the character's chest), spots (panel points
//                          where the view's pick meets a garment), mode (the drape tool in a mode through the panel), tool (the tool's counters)
// Times are of the calls themselves; nothing here is part of a scene and nothing is saved. Images are never read.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HS2Next.Api.Bridge;
using HS2Next.Api.Plugins;
using HS2Next.Api.Unity;
using HS2Next.App;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using HS2Next.UI;
using HS2Next.UI.Panels;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.LowLevel;

namespace Stp3.Test.DrapePlayerProbe
{
    public sealed class DrapePlayerProbePlugin : IPlugin
    {
        static SceneRuntime Rt => AppCore.Current.Runtime;
        static ClothPart Part => Rt.GetPart<ClothPart>() ?? throw new InvalidOperationException("no cloth part in this runtime");

        static double Round(double v) => Math.Round(v, 5);
        static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
        static double Ms(Stopwatch sw) => sw.Elapsed.TotalMilliseconds;

        IPluginContext context;
        PlayerLoopSystem saved;
        bool hooked;

        public void Load(IPluginContext ctx)
        {
            context = ctx;
            var c = ctx.Commands;
            c.Register(new CommandSpec("drapeplayer.frames", "The frame cap: vsync count and target frame rate.")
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
            c.Register(new CommandSpec("drapeplayer.idle", "Times the cloth part's calls of a frame in a scene with no cloth.")
                .Arg("n", ArgTypes.Int, "frames").Arg("keys", ArgTypes.ArrayOf(ArgTypes.String), "characters whose stages are listed"),
                a => Idle(a.Args.Get("n", 200000), a.Args.Get("keys", new List<string>())));
            c.Register(new CommandSpec("drapeplayer.rec", "Arms (on) or disarms the frame recorder; arming clears its rows.")
                .Arg("on", ArgTypes.Bool, "on or off", required: true).Arg("key", ArgTypes.String, "the character whose session and field are recorded")
                .Arg("ticks", ArgTypes.Bool, "call and time the drape tool's stroke frame function and its target pick inside the frame"),
                a => Rec(a.Args.Get("on", false), a.Args.Get("key", ""), a.Args.Get("ticks", false)));
            c.Register(new CommandSpec("drapeplayer.rec.take", "The recorder's rows since the last take, oldest first (then cleared).").WithFlags(CommandFlags.ReadOnly), _ => Take());
            c.Register(new CommandSpec("drapeplayer.press", "Begins an interactive session (the tool's press) on a worn renderer.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("part", ArgTypes.String, "the part", required: true)
                .Arg("renderer", ArgTypes.String, "the renderer", required: true).Arg("mode", ArgTypes.String, "drag, freeze, push, ...", required: true)
                .Arg("at", ArgTypes.ArrayOf(ArgTypes.Float), "the press point: world, or in the bone's space with bone").Arg("bone", ArgTypes.String, "a body bone (at is then its offset)")
                .Arg("eye", ArgTypes.ArrayOf(ArgTypes.Float), "front only from this eye").Arg("radius", ArgTypes.Float, "units").Arg("strength", ArgTypes.Float, "0-1"),
                a => Press(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Require<string>("renderer"), a.Args.Require<string>("mode"),
                           a.Args.Get("at", new List<float>()), a.Args.Get("bone", ""), a.Args.Get("eye", new List<float>()), a.Args.Get("radius", 0.4f), a.Args.Get("strength", 0.8f)));
            c.Register(new CommandSpec("drapeplayer.release", "Releases the character's interactive session (relax or not).")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("relax", ArgTypes.Bool, "the relax after the release"),
                a => new Dictionary<string, object> { ["released"] = Part.SessionRelease(a.Args.Require<string>("key"), a.Args.Get("relax", true)) });
            c.Register(new CommandSpec("drapeplayer.cancel", "Cancels the character's session.").Arg("key", ArgTypes.String, "a character", required: true),
                a => new Dictionary<string, object> { ["cancelled"] = Part.CancelSession(a.Args.Require<string>("key")) });
            c.Register(new CommandSpec("drapeplayer.bytes", "The character's native bytes: instances, field, the running session's own arrays, the masks' textures and times.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("collect", ArgTypes.Bool, "a full collection first (the managed heap's figure)"),
                a => Bytes(a.Args.Require<string>("key"), a.Args.Get("collect", false)));
            c.Register(new CommandSpec("drapeplayer.cancelfield", "Requests a bake of the character's field now and cancels it at the start of the next frame.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("voxel", ArgTypes.Float, "units"),
                a => CancelField(a.Args.Require<string>("key"), a.Args.Get("voxel", 0.05f)));
            c.Register(new CommandSpec("drapeplayer.timed", "Runs a command in process with a Stopwatch around it.")
                .Arg("command", ArgTypes.String, "the command", required: true).Arg("args", ArgTypes.Any, "its arguments (an object)"),
                a => Timed(a.Args.Require<string>("command"), a.Args.Get<object>("args", null)));
            c.Register(new CommandSpec("drapeplayer.ui.setup", "The layout reset, the character selected, the Drape panel shown, the view on the character's chest.")
                .Arg("key", ArgTypes.String, "a character", required: true), a => UiSetup(a.Args.Require<string>("key")));
            c.Register(new CommandSpec("drapeplayer.ui.spots", "Panel points where the view's pick meets the character's renderer (a grid over its bounds), with their world points.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("renderer", ArgTypes.String, "the renderer", required: true).WithFlags(CommandFlags.ReadOnly),
                a => UiSpots(a.Args.Require<string>("key"), a.Args.Require<string>("renderer")));
            c.Register(new CommandSpec("drapeplayer.ui.mode", "The drape tool in a mode through the Drape panel (off ends it).")
                .Arg("mode", ArgTypes.String, "off, drag, freeze, pin, push, smooth, restore, button", required: true), a => UiMode(a.Args.Require<string>("mode")));
            c.Register(new CommandSpec("drapeplayer.ui.tool", "The drape tool's counters.").WithFlags(CommandFlags.ReadOnly), _ => UiTool());
            c.Register(new CommandSpec("drapeplayer.mosaic.setup", "DV1p: the character's other garments and accessories hidden, the marker checker on the mosaic members' textures, the probe's cameras and light.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("keepBra", ArgTypes.Bool, "the inner top stays on (DV1's masked outfit)"),
                a => MosaicSetup(a.Args.Require<string>("key"), a.Args.Get("keepBra", false)));
            c.Register(new CommandSpec("drapeplayer.mosaic.moment", "DV1p: one moment of the walk - (a) markers and the positive control, (b) the wide pass off against on (images in memory)."), _ => MosaicMoment());
            c.Register(new CommandSpec("drapeplayer.mosaic.end", "DV1p: the members' textures back, the probe's cameras, light and textures destroyed."), _ => MosaicEnd());
            c.Register(new CommandSpec("drapeplayer.mosaic.lowfront", "DV1p: the bottom's lowest particle in front of the hips (world).").WithFlags(CommandFlags.ReadOnly)
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("part", ArgTypes.String, "the part", required: true).Arg("renderer", ArgTypes.String, "the renderer", required: true),
                a => LowFront(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Require<string>("renderer")));
            Hook();
        }

        public void Unload()
        {
            if (hooked) { PlayerLoop.SetPlayerLoop(saved); hooked = false; }
            armed = false;
        }

        // ------------------------------------------------------------ the frame recorder (player-loop systems around the script phases)

        struct UpdateBegin { }
        struct UpdateEnd { }
        struct LateBegin { }
        struct LateEnd { }
        struct FrameBegin { }
        struct FrameEnd { }

        static bool armed, ticks;
        static string recKey = "";
        static long tFrame, tUpd, tLate, updTicks, lateTicks;
        static double tickMs = -1, pickMs = -1;
        static bool pickHit;
        static readonly List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();
        // DW13
        static string cancelKey;
        static int cancelAfterFrame = -1;
        static Dictionary<string, object> cancelRead;

        void Hook()
        {
            saved = PlayerLoop.GetCurrentPlayerLoop();
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var top = loop.subSystemList;
            for (int i = 0; i < top.Length; i++)
            {
                var phase = top[i];
                var list = new List<PlayerLoopSystem>(phase.subSystemList ?? new PlayerLoopSystem[0]);
                if (i == 0) list.Insert(0, new PlayerLoopSystem { type = typeof(FrameBegin), updateDelegate = OnFrameBegin });
                if (i == top.Length - 1) list.Add(new PlayerLoopSystem { type = typeof(FrameEnd), updateDelegate = OnFrameEnd });
                for (int k = 0; k < list.Count; k++)
                {
                    var t = list[k].type;
                    if (t == typeof(UnityEngine.PlayerLoop.Update.ScriptRunBehaviourUpdate))
                    {
                        list.Insert(k, new PlayerLoopSystem { type = typeof(UpdateBegin), updateDelegate = OnUpdateBegin });
                        list.Insert(k + 2, new PlayerLoopSystem { type = typeof(UpdateEnd), updateDelegate = () => { if (armed) updTicks = Stopwatch.GetTimestamp() - tUpd; } });
                        k += 2;
                    }
                    else if (t == typeof(UnityEngine.PlayerLoop.PreLateUpdate.ScriptRunBehaviourLateUpdate))
                    {
                        list.Insert(k, new PlayerLoopSystem { type = typeof(LateBegin), updateDelegate = () => { if (armed) tLate = Stopwatch.GetTimestamp(); } });
                        list.Insert(k + 2, new PlayerLoopSystem { type = typeof(LateEnd), updateDelegate = () => { if (armed) lateTicks = Stopwatch.GetTimestamp() - tLate; } });
                        k += 2;
                    }
                }
                phase.subSystemList = list.ToArray();
                top[i] = phase;
            }
            loop.subSystemList = top;
            PlayerLoop.SetPlayerLoop(loop);
            hooked = true;
        }

        static void OnFrameBegin()
        {
            if (!armed) return;
            tFrame = Stopwatch.GetTimestamp();
            updTicks = lateTicks = 0;
            tickMs = pickMs = -1;
            pickHit = false;
        }

        static void OnUpdateBegin()
        {
            // DW13: the bake requested in an earlier frame is cancelled first thing in this one; the state is read right after
            if (cancelKey != null && Time.frameCount > cancelAfterFrame)
            {
                string k = cancelKey;
                cancelKey = null;
                try
                {
                    var p = Part;
                    var before = p.DrapeField(k);
                    int n = p.CancelField(k);
                    var after = p.DrapeField(k);
                    cancelRead = new Dictionary<string, object>
                    {
                        ["frame"] = Time.frameCount, ["cancelled"] = n, ["stateBefore"] = before.State, ["progressBefore"] = Round(before.Progress), ["stateAfter"] = after.State,
                        ["bytesAfter"] = after.Bytes, ["t"] = Stopwatch.GetTimestamp(), ["mem"] = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(),
                    };
                }
                catch (Exception e) { cancelRead = new Dictionary<string, object> { ["error"] = e.GetType().Name + ": " + e.Message }; }
            }
            if (!armed) return;
            if (ticks) ToolTick();
            tUpd = Stopwatch.GetTimestamp();
        }

        static void OnFrameEnd()
        {
            if (!armed) return;
            long now = Stopwatch.GetTimestamp();
            var row = new Dictionary<string, object>
            {
                ["f"] = Time.frameCount, ["t"] = now, ["upd"] = Round(Ms(updTicks)), ["late"] = Round(Ms(lateTicks)), ["frame"] = Round(Ms(now - tFrame)),
                ["dt"] = Round(Time.unscaledDeltaTime * 1000.0), ["mem"] = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(),
            };
            if (tickMs >= 0) { row["tick"] = Round(tickMs); row["pick"] = Round(pickMs); row["pickHit"] = pickHit; }
            if (!string.IsNullOrEmpty(recKey))
            {
                try
                {
                    var p = Part;
                    var s = p.SessionOf(recKey);
                    if (s != null) row["sess"] = new Dictionary<string, object> { ["mode"] = s.Mode, ["steps"] = s.Steps, ["relaxing"] = s.Relaxing, ["scripted"] = s.Scripted };
                    row["busy"] = p.Busy(recKey).ToString();
                    var fi = p.DrapeField(recKey);
                    row["field"] = new Dictionary<string, object> { ["state"] = fi.State, ["bytes"] = fi.Bytes, ["progress"] = Round(fi.Progress) };
                    // DW13's term (the lead's 2026-11-11 20:30): the bake object the character holds - none, running, or completed and not yet polled
                    var bk = BakeOf(p.CharaState(recKey));
                    row["bake"] = bk == null ? "none" : (bk.IsCompleted ? "completed" : "running");
                }
                catch (Exception e) { row["error"] = e.GetType().Name + ": " + e.Message; }
            }
            rows.Add(row);
            if (rows.Count > 20000) rows.RemoveAt(0);
        }

        static object Rec(bool on, string key, bool withTicks)
        {
            armed = on;
            ticks = on && withTicks;
            recKey = key ?? "";
            if (on) rows.Clear();
            return new Dictionary<string, object> { ["armed"] = armed, ["ticks"] = ticks, ["key"] = recKey, ["frame"] = Time.frameCount };
        }

        static object Take()
        {
            var l = new List<Dictionary<string, object>>(rows);
            rows.Clear();
            var r = new Dictionary<string, object> { ["rows"] = l, ["frame"] = Time.frameCount, ["frequency"] = Stopwatch.Frequency, ["now"] = Stopwatch.GetTimestamp() };
            if (cancelRead != null) { r["cancel"] = cancelRead; }
            return r;
        }

        // ------------------------------------------------------------ the drape tool's stroke frame (DW5, the lead's ruling: the tool's own function inside the timed frame)

        static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly FieldInfo BakeField = typeof(ClothChara).GetField("bake", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>The character's field bake object (ClothChara's private field; null when it holds none or has no cloth state).</summary>
        static HS2Next.ClothKernel.BodyFieldBake BakeOf(ClothChara c) => c == null ? null : BakeField?.GetValue(c) as HS2Next.ClothKernel.BodyFieldBake;
        static readonly MethodInfo ToolTickMethod = typeof(DrapeTool).GetMethod("Tick", Inst, null, Type.EmptyTypes, null);
        static readonly FieldInfo PressField = typeof(DrapeTool).GetField("press", Inst);
        static readonly MethodInfo TargetPickMethod = typeof(DrapeTool).GetMethod("TargetPick", Inst);

        static DrapeTool Tool => UiHost.Current?.Context?.Tools?.Current as DrapeTool;

        /// <summary>
        /// While the tool holds a stroke (any mode but drag and button), its per-frame function Tick (the target pick of the press's ray against the garment as it
        /// stands, then the brush point: StudioOps.DrapePoint, which moves the particles and writes the port) is called here, before the panel ticker's own
        /// call in the Update phase (that one then finds the frame painted and returns): its time is the stroke frame's tool work. The target pick is then
        /// timed alone on the same press and ray (its share). Reflection: both are private members of the tool.
        /// </summary>
        static void ToolTick()
        {
            var tool = Tool;
            if (tool == null || !tool.Pressing || ToolTickMethod == null || PressField == null) return;
            var pr = PressField.GetValue(tool);
            if (pr == null) return;
            var pt = pr.GetType();
            var session = pt.GetField("Session")?.GetValue(pr) as string;
            if (session == null || session == DrapeModes.Drag) return;
            var sw = Stopwatch.StartNew();
            ToolTickMethod.Invoke(tool, null);
            tickMs = Ms(sw);
            if (TargetPickMethod != null)
            {
                var ray = (Ray)pt.GetField("Ray").GetValue(pr);
                var args = new object[] { pr, ray, null, null };
                sw.Restart();
                pickHit = (bool)TargetPickMethod.Invoke(tool, args);
                pickMs = Ms(sw);
            }
        }

        // ------------------------------------------------------------ no cloth (DW1, as 7.1's EW1)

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
            return new Dictionary<string, object>
            {
                ["frames"] = n, ["usPerFrame"] = Round(ms * 1000.0 / n), ["bytes"] = alloc, ["collections"] = collections, ["emptyLoopUs"] = Round(nothing * 1000.0 / n),
                ["allocationControl"] = control, ["controlCollections"] = controlCollections, ["active"] = part.Active, ["charas"] = part.CharaCount,
                ["extraColliders"] = part.ExtraColliderCount, ["clothStages"] = ClothStages(keys), ["keys"] = keys.Count,
            };
        }

        // ------------------------------------------------------------ sessions

        static ClothGarmentKey KeyOf(string node, string part, string renderer)
        {
            foreach (var w in Part.Worn(node))
                if (string.Equals(w.Part, part, StringComparison.Ordinal))
                    foreach (var r in w.Renderers)
                        if (string.Equals(r.Renderer, renderer, StringComparison.Ordinal)) return r.Key;
            throw new InvalidOperationException("no worn renderer " + renderer + " of " + part + " on " + node);
        }

        static Vector3 V(List<float> v) => v != null && v.Count == 3 ? new Vector3(v[0], v[1], v[2]) : throw new ArgumentException("a point is [x, y, z]");

        static object Press(string node, string part, string renderer, string mode, List<float> at, string bone, List<float> eye, float radius, float strength)
        {
            var key = KeyOf(node, part, renderer);
            var p = V(at);
            if (!string.IsNullOrEmpty(bone))
            {
                var bones = Rt.FindChara(node)?.Context?.BodyBones ?? throw new InvalidOperationException("no body bones on " + node);
                if (!bones.TryGetValue(bone, out var t) || !t) throw new InvalidOperationException("no bone " + bone);
                p = t.TransformPoint(p);
            }
            var b = new DrapeBegin { Mode = mode, Radius = radius, Strength = strength, At = p, Centre = -1, Points = null };
            if (eye != null && eye.Count == 3) b.Eye = V(eye);
            var run = Part.BeginSession(node, key, b, new ExecuteOptions { Source = CommandSource.User, Label = mode });
            return new Dictionary<string, object> { ["done"] = run.Done, ["code"] = run.ErrorCode, ["error"] = run.Error, ["frame"] = Time.frameCount };
        }

        // ------------------------------------------------------------ bytes (DW12, DW8)

        static readonly FieldInfo SessionField = typeof(ClothChara).GetField("Session", Inst);

        /// <summary>The native arrays reachable from a session (its own, its request frame's snapshot, its relax), not those of the character, its instances,
        /// their kernel objects or the body field (counted apart when the snapshot owns its field).</summary>
        static long SessionArrays(object session, out int arrays, out List<string> names)
        {
            var seen = new HashSet<object>(ReferenceComparer.Instance);
            var listed = new List<string>();
            int count = 0;
            long total = 0;
            void Walk(object o, string path, int depth)
            {
                if (o == null || depth > 6) return;
                var t = o.GetType();
                if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Unity.Collections.NativeArray<>))
                {
                    bool created = (bool)t.GetProperty("IsCreated").GetValue(o);
                    if (!created) return;
                    int len = (int)t.GetProperty("Length").GetValue(o);
                    long b = (long)len * UnsafeUtility.SizeOf(t.GetGenericArguments()[0]);
                    total += b;
                    count++;
                    if (listed.Count < 40) listed.Add(path + " " + b);
                    return;
                }
                if (t.IsPrimitive || t.IsEnum || o is string || t.IsPointer) return;
                // other Unity.Collections containers (their non-generic enumerators throw): not walked, named
                if (t.Namespace != null && t.Namespace.StartsWith("Unity.Collections", StringComparison.Ordinal)) { if (listed.Count < 40) listed.Add(path + " " + t.Name + " (not counted)"); return; }
                if (!t.IsValueType && !seen.Add(o)) return;
                if (o is ClothChara || o is ClothInstance || o is ClothPart || o is SceneRuntime || o is HS2Next.ClothKernel.BodyField || o is UnityEngine.Object) return;
                try
                {
                    if (o is IDictionary d) { foreach (DictionaryEntry e in d) Walk(e.Value, path + "[]", depth + 1); return; }
                    if (o is IEnumerable en && !(o is string)) { int i = 0; foreach (var x in en) { Walk(x, path + "[" + i + "]", depth + 1); if (++i > 4096) break; } return; }
                }
                catch (Exception e) { if (listed.Count < 40) listed.Add(path + " not walked: " + e.GetType().Name); return; }
                var asm = t.Assembly.GetName().Name;
                bool ours = asm == "Assembly-CSharp" || asm.StartsWith("HS2Next", StringComparison.Ordinal) || (t.IsGenericType && t.FullName != null && t.FullName.StartsWith("System.ValueTuple", StringComparison.Ordinal));
                if (!ours) return;
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (f.FieldType.IsPrimitive || f.FieldType.IsEnum || f.FieldType == typeof(string)) continue;
                    object v;
                    try { v = f.GetValue(o); } catch { continue; }
                    Walk(v, path + "." + f.Name, depth + 1);
                }
            }
            Walk(session, "session", 0);
            arrays = count;
            names = listed;
            return total;
        }

        sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }

        static object Bytes(string key, bool collect)
        {
            var c = Part.CharaState(key) ?? throw new InvalidOperationException("no cloth state on " + key);
            var inst = new List<object>();
            foreach (var i in c.Instances)
                inst.Add(new Dictionary<string, object>
                {
                    ["part"] = i.Key.Part, ["renderer"] = i.Key.Renderer, ["particles"] = i.Sim?.Graph.ParticleCount ?? 0, ["bytes"] = i.Bytes, ["simBytes"] = i.Sim?.Bytes ?? 0,
                });
            var r = new Dictionary<string, object> { ["total"] = c.Bytes, ["instances"] = inst, ["fieldBytes"] = c.Field?.Bytes ?? 0, ["frame"] = Time.frameCount };
            if (collect) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }
            r["heap"] = GC.GetTotalMemory(false);
            var s = SessionField?.GetValue(c);
            if (s != null)
            {
                long b = SessionArrays(s, out int n, out var names);
                var st = s.GetType().GetField("In", Inst)?.GetValue(s);
                bool owns = st != null && (bool)(st.GetType().GetField("OwnsField", Inst)?.GetValue(st) ?? false);
                long fb = owns ? ((st.GetType().GetField("Field", Inst)?.GetValue(st) as HS2Next.ClothKernel.BodyField)?.Bytes ?? 0) : 0;
                r["session"] = new Dictionary<string, object> { ["arrays"] = n, ["bytes"] = b, ["ownsField"] = owns, ["fieldBytes"] = fb, ["listed"] = names };
            }
            // the character's masks (ClothChara.Masks, public since R's set 5): the last coverage time, the first readback's, the textures it owns
            var m = c.Masks;
            if (m != null)
            {
                var tex = new List<object>();
                foreach (var name in new[] { ClothMaskSet.UpperName, ClothMaskSet.LowerName, ClothMaskSet.BraName })
                {
                    var t2 = m.TextureOf(name);
                    if (t2) tex.Add(new Dictionary<string, object> { ["which"] = name, ["w"] = t2.width, ["h"] = t2.height, ["format"] = t2.format.ToString(), ["mips"] = t2.mipmapCount, ["bytes"] = (long)t2.width * t2.height * 4 });
                }
                r["masks"] = new Dictionary<string, object> { ["lastMs"] = Round(m.LastMs), ["readbackMs"] = Round(m.ReadbackMs), ["textures"] = tex, ["owned"] = ClothMasks.OwnedTextures };
            }
            return r;
        }

        // ------------------------------------------------------------ DW13

        static object CancelField(string key, float voxel)
        {
            var p = Part;
            var before = p.DrapeField(key);
            long memBefore = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            var run = p.Bake(key, voxel);
            var now = p.DrapeField(key);
            cancelRead = null;
            cancelKey = key;
            cancelAfterFrame = Time.frameCount;
            return new Dictionary<string, object>
            {
                ["frame"] = Time.frameCount, ["stateBefore"] = before.State, ["bytesBefore"] = before.Bytes, ["stateNow"] = now.State, ["runDone"] = run.Done, ["code"] = run.ErrorCode,
                ["memBefore"] = memBefore,
                ["t"] = Stopwatch.GetTimestamp(),
            };
        }

        // ------------------------------------------------------------ a command timed in process (DW9)

        object Timed(string cmd, object args)
        {
            var sw = Stopwatch.StartNew();
            var reply = context.Request(cmd, args);
            double ms = Ms(sw);
            return new Dictionary<string, object> { ["ms"] = Round(ms), ["ok"] = reply.Ok, ["reply"] = reply.Json, ["code"] = reply.Code };
        }

        // ------------------------------------------------------------ the UI (DW3, DW5, DW14)

        static UiContext Ui => UiHost.Current?.Context ?? throw new InvalidOperationException("no UI in this player (started with -noUi?)");

        static object UiSetup(string key)
        {
            var ui = Ui;
            ui.Shell.ResetLayout();
            ui.Ops.Select(new[] { key });
            DrapeUiModule.Show(ui);
            ui.Shell.ShowPanel(DrapeUiModule.PanelId);
            var bones = Rt.FindChara(key).Context.BodyBones;
            var at = bones.TryGetValue("cf_J_Spine02", out var b) ? b.position : bones["cf_J_Hips"].position;
            ui.Viewport.Camera.SetView(at, new Vector3(8, 180, 0), 30, 23);
            ui.Viewport.Camera.Flush();
            return new Dictionary<string, object> { ["panel"] = DrapePanel.Current != null, ["at"] = new[] { at.x, at.y, at.z }, ["frame"] = Time.frameCount };
        }

        static object UiSpots(string key, string renderer)
        {
            var ui = Ui;
            var vp = ui.Viewport;
            var wb = vp.Element.worldBound;
            var panel = UiHost.Current.Root.panel;
            var smr = Rt.HolderOf(key).GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == renderer);
            if (!smr) throw new InvalidOperationException("no renderer " + renderer + " on " + key);
            var filter = new ToolPickFilter { CharactersOnly = true };
            var c = smr.bounds.center;
            var e = smr.bounds.extents;
            var spots = new List<object>();
            for (int i = 0; i < 15 * 15; i++)
            {
                float fx = (i % 15) / 14f - 0.5f, fy = (i / 15) / 14f - 0.5f;
                var w = c + new Vector3(e.x * fx * 1.4f, e.y * fy * 1.4f, 0);
                var p = (Vector2)vp.Gizmo.ToPanel(w);
                if (!wb.Contains(p) || panel.Pick(p) != vp.Element) continue;
                var hit = ui.Tools.Pick(vp.RayAt(p), filter);
                if (!hit.Hit || hit.Renderer != smr) continue;
                spots.Add(new Dictionary<string, object> { ["x"] = p.x, ["y"] = p.y, ["world"] = new[] { hit.Point.x, hit.Point.y, hit.Point.z }, ["eye"] = Eye(vp) });
            }
            return new Dictionary<string, object> { ["spots"] = spots, ["view"] = new[] { wb.x, wb.y, wb.width, wb.height } };
        }

        static float[] Eye(HS2Next.UI.Viewport.ViewportHost vp)
        {
            var cam = vp.ViewCamera;
            if (!cam) return null;
            var p = cam.transform.position;
            return new[] { p.x, p.y, p.z };
        }

        static object UiMode(string mode)
        {
            var ui = Ui;
            if (mode == DrapeTool.ModeOff)
            {
                if (ui.Tools.Current is DrapeTool t) ui.Tools.End(t);
                return new Dictionary<string, object> { ["running"] = ui.Tools.Running, ["mode"] = (ui.Tools.Current as DrapeTool)?.Mode };
            }
            var panel = DrapePanel.Current ?? DrapeUiModule.Show(ui) ?? throw new InvalidOperationException("no Drape panel");
            bool ok = panel.BeginTool(mode);
            return new Dictionary<string, object> { ["begun"] = ok, ["running"] = ui.Tools.Running, ["mode"] = (ui.Tools.Current as DrapeTool)?.Mode };
        }

        static object UiTool()
        {
            var t = Tool;
            var vp = UiHost.Current?.Context?.Viewport;
            if (t == null) return new Dictionary<string, object> { ["running"] = false, ["surfacePickMs"] = vp != null ? Round(vp.Picker.LastSurfaceMs) : -1 };
            return new Dictionary<string, object>
            {
                ["running"] = true, ["mode"] = t.Mode, ["pressing"] = t.Pressing, ["hoverPicks"] = t.HoverPicks, ["claimed"] = t.Claimed, ["refused"] = t.Refused,
                ["strokePoints"] = t.StrokePoints, ["strokeMisses"] = t.StrokeMisses, ["status"] = t.StatusKey, ["surfacePickMs"] = vp != null ? Round(vp.Picker.LastSurfaceMs) : -1,
                ["frame"] = Time.frameCount, ["t"] = Stopwatch.GetTimestamp(),
            };
        }

        // ------------------------------------------------------------ DV1p (the lead's ruling): DV1's mosaic walk in the player, images in memory only
        // The procedure of Editor/MosaicTest_Drape.cs (DV1) with the probe's own cameras: the member o_mnpb seen from the best of nine directions at 16 units,
        // 960 x 540; (a) marker pixels in the footprint (the members' own textures carry the marker checker) and the positive control (the members on a plain
        // unlit material with the marker, the wide pass off); (b) the wide pass off against on: enqueued with >= 1 group, the changed pixels counted by the
        // group's grid cells (blocks), the cells of more than one colour (mixed), the changed share of the footprint dilated by 1.5 blocks. The wide pass's
        // coverage view is compiled only in the Editor (MosaicWide.DebugView), so the player's (b) reads the pixels the pass changes. Nothing is written.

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

        static T MKeep<T>(T o) where T : UnityEngine.Object { mTrash.Add(o); return o; }

        static HS2Next.Chara.CharaContext Ctx(string key) => Rt.FindChara(key)?.Context ?? throw new InvalidOperationException("no built character " + key);

        static HS2Next.Chara.Mosaic.MosaicMember Focus(HS2Next.Chara.CharaContext ctx) =>
            HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx)?.Members.FirstOrDefault(m => m.Renderer && m.Renderer.name == "o_mnpb");

        static Camera MCam(bool post)
        {
            var go = MKeep(new GameObject("drapeprobe_mosaic_cam"));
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
                // a failed read-back is an error, not a black image the judges would count as data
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
        static Color[] MFlatRender(Camera cam, int w, int h, HS2Next.Chara.CharaContext ctx, Texture tex)
        {
            var urp = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool post = urp.renderPostProcessing, wide = HS2Next.MosaicWide.Enabled;
            urp.renderPostProcessing = false; HS2Next.MosaicWide.Enabled = false;
            var saved = new List<(Material m, Texture t, Vector2 sc, Vector2 of, float mode, Color c)>();
            foreach (var mm in HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members)
                foreach (var mat in mm.Renderer.sharedMaterials)
                {
                    if (!mat || saved.Exists(x => x.m == mat)) continue;
                    saved.Add((mat, mat.GetTexture("_MainTex"), mat.GetTextureScale("_MainTex"), mat.GetTextureOffset("_MainTex"), mat.GetFloat("_MosaicMode"), mat.GetColor("_Color")));
                    mat.SetTexture("_MainTex", tex); mat.SetTextureScale("_MainTex", Vector2.one); mat.SetTextureOffset("_MainTex", Vector2.zero);
                    mat.SetFloat("_MosaicMode", 1f); mat.SetColor("_Color", Color.white);
                }
            Shader.SetGlobalFloat(UnlitId, 1f);
            try { return MRender(cam, w, h); }
            finally
            {
                foreach (var x in saved)
                {
                    x.m.SetTexture("_MainTex", x.t); x.m.SetTextureScale("_MainTex", x.sc); x.m.SetTextureOffset("_MainTex", x.of);
                    x.m.SetFloat("_MosaicMode", x.mode); x.m.SetColor("_Color", x.c);
                }
                Shader.SetGlobalFloat(UnlitId, 0f); urp.renderPostProcessing = post; HS2Next.MosaicWide.Enabled = wide;
            }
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

        static object MosaicSetup(string key, bool keepBra)
        {
            MosaicEnd();
            var ctx = Ctx(key);
            for (int k = keepBra ? 3 : 2; k < ctx.Clothes.Length; k++) if (ctx.Clothes[k]) ctx.Clothes[k].SetActive(false);
            foreach (var a in ctx.Accessories) if (a?.Object) a.Object.SetActive(false);
            foreach (var s in ctx.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
            var focus = Focus(ctx) ?? throw new InvalidOperationException("no mosaic member o_mnpb");
            mKey = key;
            mWide = HS2Next.MosaicWide.Enabled;
            var hips = ctx.BodyBones["cf_J_Hips"];
            mLocalView = Quaternion.Inverse(hips.rotation) * new Vector3(0f, -.8f, .6f).normalized;
            mYellow = MFlat(new Color32(255, 255, 0, 255));
            mMarker = MChecker(2048, 5);
            foreach (var mm in HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members)
                foreach (var mat in mm.Renderer.sharedMaterials)
                    if (mat && mat.HasProperty("_MainTex") && !mSaved.Exists(x => x.m == mat)) { mSaved.Add((mat, mat.GetTexture("_MainTex"))); mat.SetTexture("_MainTex", mMarker); }
            var lg = MKeep(new GameObject("drapeprobe_mosaic_light"));
            mLight = lg.AddComponent<Light>();
            mLight.type = LightType.Directional; mLight.intensity = 1f; mLight.color = Color.white; mLight.shadows = LightShadows.None;
            HS2Next.RenderingLayers.ApplyToLight(mLight);
            lg.transform.rotation = Quaternion.Euler(40f, 160f, 0f);
            camA = MCam(false);
            camB = MCam(true);
            return new Dictionary<string, object> { ["members"] = HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members.Count, ["focus"] = focus.Renderer.name, ["materials"] = mSaved.Count };
        }

        static object MosaicEnd()
        {
            foreach (var (m, t) in mSaved) if (m) m.SetTexture("_MainTex", t);
            mSaved.Clear();
            if (mKey != null) HS2Next.MosaicWide.Enabled = mWide;
            Shader.SetGlobalFloat(UnlitId, 0f);
            foreach (var o in mTrash) if (o) UnityEngine.Object.Destroy(o);
            mTrash.Clear();
            camA = camB = null; mLight = null; mMarker = mYellow = null; mKey = null;
            return new Dictionary<string, object> { ["ended"] = true };
        }

        static object MosaicMoment()
        {
            if (mKey == null || !camA) throw new InvalidOperationException("drapeplayer.mosaic.setup first");
            var ctx = Ctx(mKey);
            var focus = Focus(ctx) ?? throw new InvalidOperationException("no mosaic member o_mnpb");
            var hips = ctx.BodyBones["cf_J_Hips"];
            bool wide0 = HS2Next.MosaicWide.Enabled;
            var row = new Dictionary<string, object> { ["frame"] = Time.frameCount };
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
                row["view"] = best; row["footprint"] = fpn;
                if (fpn < MLeast) { row["judged"] = false; return row; }
                row["judged"] = true;
                // (a) as DV1 (the wide pass off, as MosaicTest_Drape reads it): the marker in the footprint; the positive control with the members on a plain
                // unlit material
                int mk = Markers(MRender(camA, MW, MH), fp);
                // the positive control's plain material: the app's unlit texture shader (in the player; URP's Unlit is not built in)
                var plainShader = Shader.Find("HS2Next/Unlit/Texture") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? throw new InvalidOperationException("no unlit shader for the control");
                var plain = MKeep(new Material(plainShader));
                plain.SetTexture("_MainTex", mMarker);
                if (plain.HasProperty("_BaseMap")) { plain.SetTexture("_BaseMap", mMarker); plain.SetColor("_BaseColor", Color.white); }
                row["controlShader"] = plainShader.name;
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
                // (b): the wide pass off against on in camB's view (post-processing on)
                var fpb = MFootprint(camB, MW, MH, ctx, 0);
                // the members' visible pixels in camB's view (drawn flat, depth-tested): a drape that covers more of the member legitimately draws fewer cells
                row["visible"] = fpb.Count(v => v);
                HS2Next.MosaicWide.Enabled = false;
                var off = MRender(camB, MW, MH);
                HS2Next.MosaicWide.Enabled = true;
                int e0 = HS2Next.MosaicWideFeature.EnqueuedCount;
                var on = MRender(camB, MW, MH);
                bool ran = HS2Next.MosaicWideFeature.EnqueuedCount > e0 && HS2Next.MosaicWideFeature.LastGroups.Count > 0;
                row["ran"] = ran;
                row["groups"] = HS2Next.MosaicWideFeature.LastGroups.Count;
                if (!ran) { row["blocks"] = 0; row["mixed"] = 0; row["changed"] = 0; return row; }
                var g = HS2Next.MosaicWideFeature.LastGroups[0];
                float B = g.Block;
                var sets = new Dictionary<long, HashSet<Color>>();
                var changedAt = new bool[off.Length];
                int changed = 0;
                for (int y = 0; y < MH; y++)
                    for (int x = 0; x < MW; x++)
                    {
                        int i = y * MW + x;
                        if (off[i] == on[i]) continue;
                        changed++;
                        changedAt[i] = true;
                        long kx = (long)Mathf.Floor((x + 0.5f - g.Anchor.x) / B), ky = (long)Mathf.Floor((y + 0.5f - g.Anchor.y) / B);
                        long k = kx * 1000000 + ky;
                        if (!sets.TryGetValue(k, out var set)) sets[k] = set = new HashSet<Color>();
                        set.Add(on[i]);
                    }
                // the footprint dilated by 1.5 blocks and the share of it the pass changed (printed, not judged)
                int ir = Mathf.CeilToInt(1.5f * B), dil = 0, dilChanged = 0;
                float r2 = 1.5f * B * 1.5f * B;
                var seen = new bool[off.Length];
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
                // 73f: the judge's own seeds on the pass's grid; the seeded member px and their 1.5-block dilation against the wide pass's changed px
                var sd = MSeeds(camB, MW, MH, ctx, B, g.Anchor, out var seededPx);
                if (seededPx != null)
                {
                    int sPx = 0, sCov = 0, sDil = 0, sDilCov = 0;
                    var sSeen = new bool[seededPx.Length];
                    for (int y = 0; y < MH; y++)
                        for (int x = 0; x < MW; x++)
                        {
                            if (!seededPx[y * MW + x]) continue;
                            sPx++;
                            if (changedAt[y * MW + x]) sCov++;
                            for (int dy = -ir; dy <= ir; dy++)
                                for (int dx = -ir; dx <= ir; dx++)
                                {
                                    int xx = x + dx, yy = y + dy;
                                    if (xx < 0 || yy < 0 || xx >= MW || yy >= MH || dx * dx + dy * dy > r2) continue;
                                    int j = yy * MW + xx;
                                    if (sSeen[j]) continue;
                                    sSeen[j] = true; sDil++;
                                    if (changedAt[j]) sDilCov++;
                                }
                        }
                    sd["seededPx"] = sPx; sd["seededCovered"] = sCov; sd["seededDilated"] = sDil; sd["seededDilatedCovered"] = sDilCov;
                }
                row["seeds"] = sd;
                return row;
            }
            finally { HS2Next.MosaicWide.Enabled = wide0; }
        }

        static Texture2D sYellow, sCyan, sBlack, sWhite;

        /// <summary>The 73f rule's constants as the player has them (MosaicLayerPass.Theta, MosaicWidePass.SeedK; read by name so the probe builds against any
        /// player; -1 when the player has none).</summary>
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
        /// object (not the body renderer itself) is on the body's surface; every other member is 3D (not the product's BodySurface flag).</summary>
        static bool MSurfaceBySpec(HS2Next.Chara.Mosaic.MosaicMember m, HS2Next.Chara.CharaContext owner)
        {
            if (owner == null || !owner.Body || m == null || !(m.Renderer is SkinnedMeshRenderer s) || s == owner.BodyRenderer) return false;
            if (!s.transform.IsChildOf(owner.Body.transform)) return false;
            string n = s.name.Replace("(Clone)", "").Replace("(Instance)", "").Trim();
            return n == "o_mnpa" || n == "o_mnpb";
        }

        /// <summary>(73f, M's "For the integration" (1)) The seeds of the wide mosaic by the judge's own count, as MosaicTest_Seeds.SeededPixels counts them, on
        /// the grid (block, anchor) of the pass's first group: the members flat with the character's blended renderers off (surface yellow, 3D cyan), flat black
        /// and flat white with them on (opacity 1 - the largest channel of white - black; at least Theta = not visible), the surface members alone (every other
        /// renderer and the 3D members off). A block seeds when it holds a visible 3D member pixel, or when its visible surface-member pixels are at least SeedK
        /// of the surface members' own pixels in it.</summary>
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

        /// <summary>The bottom's lowest particle in front of the hips (MosaicTest_Drape's choice for its drag), world.</summary>
        static object LowFront(string key, string part, string renderer)
        {
            var k = KeyOf(key, part, renderer);
            var p = Part;
            var x = new Vector3[p.Instance(key, k)?.Particles ?? 0];
            p.WorldNow(key, k, x);
            var hips = Ctx(key).BodyBones["cf_J_Hips"];
            int lo = -1;
            for (int i = 0; i < x.Length; i++) { var l = hips.InverseTransformPoint(x[i]); if (l.z < 0f) continue; if (lo < 0 || x[i].y < x[lo].y) lo = i; }
            if (lo < 0) throw new InvalidOperationException("no particle in front of the hips");
            return new Dictionary<string, object> { ["particle"] = lo, ["at"] = new[] { x[lo].x, x[lo].y, x[lo].z }, ["particles"] = x.Length };
        }
    }
}
