// ClothTest in play mode (row ClothTest.play, port 17989): the live clock with the app's frames, maps, and a scene saved and loaded in the app.
//   EK8  live under the real clock: a paused scene moves no particle over 60 frames; scene.step {n: 60} equals 60 recorded frames bit for bit (each from the
//        same fresh state; the recording's frames are tiny and deleted, never opened); a running frame over maxSubsteps drops the rest, counted
//   EC9  the map floor through the map query: on the first 50 map rows that load, a sheet dropped onto the patch under BR-Chan rests within 0.02 units of
//        the query's height (plus half the thickness)
//   EC13 the live floor under a still character follows the map: a finished map.load reads the patch again from the map; a map moved by map.set is read
//        once, on the first live step it held still, its height under the patch's centre moved with it
//   EL9  a scene with a live garment saved and loaded in the app (scene.save / scene.load through the bridge, as the UI's buttons call them) gives the same
//        next 600 live frames, as EK7 does headless
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HS2Next.App;
using HS2Next.ClothKernel;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static partial class ClothTest
{
    static string PlayReport => Arg("-report") ?? Path.Combine(OutDir, "cloth_play_report.txt");
    static JObject pLast;
    static string pLastText;
    static bool POk => pLast?.Value<bool?>("ok") == true;

    static bool POpen(string id, string title)
    {
        if (!Want(id)) return false;
        current = id;
        rep.AppendLine();
        rep.AppendLine($"== {id} {title}");
        return true;
    }

    static IEnumerator PCall(AppCore app, object req, double timeoutSec = 300)
    {
        string json = req is string s ? s : JsonConvert.SerializeObject(req);
        var t = app.Bridge.Execute(json);
        float until = Time.realtimeSinceStartup + (float)timeoutSec;
        while (!t.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
        pLastText = t.IsCompleted ? (t.IsFaulted ? "{\"ok\":false,\"error\":\"faulted\"}" : t.Result) : "{\"ok\":false,\"code\":\"timeout\"}";
        try { pLast = JObject.Parse(pLastText); }
        catch (Exception) { pLast = new JObject { ["ok"] = false, ["error"] = "unparsable: " + pLastText }; }
    }

    static IEnumerator PFrames(int n) => PlayModeHarness.WaitFrames(n);

    static string PlayUserData => "Spike/out/cloth/play_userdata";
    static string PlayLaunch =>
        "{\"app\":{\"autoStart\":true},\"ui\":{\"enabled\":" + (Array.IndexOf(TestArgs.Get(), "-noUi") >= 0 ? "false" : "true") + ",\"language\":\"en\"},\"userData\":\"" + PlayUserData + "\",\"bridge\":{\"port\":" + (Arg("-port") ?? PlayPort.ToString()) +
        ",\"outputDir\":\"Spike/out/cloth/play_out\",\"allowQuit\":false}}";

    public static void RunPlay()
    {
        Directory.CreateDirectory(OutDir);
        File.WriteAllText(PlayReport, "SUMMARY: 0 PASS, 1 FAIL\nClothTest.play: started, no result yet\n", new UTF8Encoding(false));
        PlayModeHarness.Start("ClothTest.PlayMain", PlayReport, 40, true, PlayLaunch);
    }

    static IEnumerator PlayMain()
    {
        Begin();
        var sw = Stopwatch.StartNew();
        rep.AppendLine($"ClothTest.play (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}, screen {Screen.width}x{Screen.height}); {Load()}");
        try { LoadTargets(); }
        catch (Exception e) { current = "play"; Check("targets", false, e.ToString()); }
        var parts = Parts("Play_", typeof(IEnumerator));
        Info("parts: " + string.Join(", ", parts.Select(p => p.Name.Substring("Play_".Length))));
        foreach (var p in parts)
        {
            current = p.Name;
            IEnumerator body = null;
            try { body = (IEnumerator)p.Invoke(null, null); }
            catch (Exception e) { Check("part " + p.Name + " started", false, (e.InnerException ?? e).ToString()); }
            while (body != null)
            {
                object cur;
                try { if (!body.MoveNext()) break; cur = body.Current; }
                catch (Exception e) { Check("part " + p.Name + " ran without an exception", false, e.ToString()); break; }
                yield return cur;
            }
        }
        End(PlayReport, sw, "ClothTest.RunPlay (play mode)");
        Debug.Log($"CLOTH PLAY TEST DONE: {passes} PASS, {fails} FAIL");
        PlayModeHarness.ExitCode = fails > 0 ? 1 : 0;
    }

    static IEnumerator WaitApp(bool[] ready)
    {
        yield return PlayModeHarness.WaitUntil(() => AppCore.Current != null && AppCore.Current.Stage != AppStage.Starting, 240, ready);
    }

    /// <summary>A fresh scene with BR-Chan in the idle row (running) and her top live, the clock paused; her node id.</summary>
    static IEnumerator LiveScene(AppCore app, string[] key, ClothGarmentKey?[] top)
    {
        HS2Next.Motion.Face.FaceSetup.Seed = 0x5eed;
        yield return PCall(app, new { cmd = "scene.new" });
        yield return PCall(app, new { cmd = "scene.pause", paused = true });
        yield return PCall(app, new { cmd = "chara.load", path = femaleRel, sex = "female" });
        string k = Key(pLast);
        key[0] = k;
        yield return PCall(app, new { cmd = "chara.anime", key = k, group = 19, category = 0, no = 0, time = 0.2f, speed = 1f });
        yield return PFrames(2);
        var rt = app.Runtime;
        var part = rt.GetPart<ClothPart>();
        var w = part.Worn(k)?.FirstOrDefault(p => ClothPartKeys.Same(p.Part, "clothes:top"))?.Renderers.FirstOrDefault(r => r.Renderer == TopRenderer);
        if (w == null) { top[0] = null; yield break; }
        var b = ((CharaNodeState)rt.Model.Find(k).State).Cloth.Clone();
        ClothEdits.Use(b, w.Key, ClothPartEntry.ModeLive, null, out _);
        rt.Session.Commands.Execute(new ClothEditCommand(k, b), ExecuteOptions.NotRecorded);
        rt.ApplyNow();
        top[0] = w.Key;
    }

    static string StateSha(AppCore app, string k, ClothGarmentKey key)
    {
        var i = app.Runtime.GetPart<ClothPart>().CharaState(k)?.Instances.FirstOrDefault(x => x.Key.Equals(key));
        return i == null ? "none" : Sha(i.Sim.State.X);
    }

    static IEnumerator Play_A_Clock()
    {
        if (!POpen("EK8", "live under the real clock: the pause, scene.step against a recording, the dropped substeps")) yield break;
        var ready = new bool[1];
        yield return WaitApp(ready);
        var app = AppCore.Current;
        if (!Check("the app runs with its bridge and runtime", ready[0] && app?.Stage == AppStage.Ready && app.Bridge != null)) yield break;
        var key = new string[1];
        var top = new ClothGarmentKey?[1];

        // the pause holds, and the garment moves while the clock runs
        yield return LiveScene(app, key, top);
        if (!Check("BR-Chan's top as a live instance", top[0] != null)) yield break;
        var inst = app.Runtime.GetPart<ClothPart>().CharaState(key[0]).Instances.First(x => x.Key.Equals(top[0].Value));
        var x0 = inst.Sim.State.X.ToArray();
        yield return PFrames(60);
        var x1 = inst.Sim.State.X.ToArray();
        int movedPaused = 0;
        for (int i = 0; i < x0.Length; i++) if (!x0[i].Equals(x1[i])) movedPaused++;
        yield return PCall(app, new { cmd = "scene.pause", paused = false });
        yield return PFrames(30);
        var x2 = inst.Sim.State.X.ToArray();
        float most = 0f;
        for (int i = 0; i < x1.Length; i++) most = Mathf.Max(most, math.distance(x1[i], x2[i]));
        Check($"a paused scene moves no particle over 60 frames (present: running, the garment moved {F(most)} > 0.05)", movedPaused == 0 && most > 0.05f, $"{movedPaused} moved while paused");

        // a running frame over maxSubsteps: a frame of 0.1 s is clamped to 1/20 s by the character's motion (24 substeps), so the cap is set to 8
        var c = app.Runtime.GetPart<ClothPart>().CharaState(key[0]);
        var wb = app.Runtime.Model.Cloth?.Clone() ?? new SceneClothWorld();
        ClothValues.Set(wb, ClothValues.MaxSubsteps, JToken.FromObject(8), out _);
        app.Runtime.Session.Commands.Execute(new ClothWorldEditCommand(wb), ExecuteOptions.NotRecorded);
        app.Runtime.ApplyNow();
        // a running frame of 1/20 s (the character's clamp) has 24 substeps of 1/480 s: the stage's step as the motion pass calls it, outside a step and a recording
        long d0 = c.Dropped;
        for (int f = 0; f < 3; f++) c.StepLive(0.05f);
        long dropped = c.Dropped - d0;
        Check("running frames over maxSubsteps drop the rest and count them", dropped >= 3 * 15 && c.LastSubsteps == 8, $"{dropped} substeps dropped in 3 frames of 0.05 s (cap 8; 15 or 16 a frame by the float sum), {c.LastSubsteps} solved in the last");
        // ... and inside scene.step nothing is dropped
        yield return PCall(app, new { cmd = "scene.pause", paused = true });
        long d1 = c.Dropped;
        app.Runtime.Step(3, 0.05f);
        Check("inside scene.step no substep is dropped (3 steps of 0.05 s at cap 8)", c.Dropped == d1, $"{c.Dropped - d1} dropped");

        // scene.step {n: 60} against 60 recorded frames, each from the same fresh state
        yield return LiveScene(app, key, top);
        yield return PCall(app, new { cmd = "scene.step", n = 60, dt = Dt });
        string stepped = StateSha(app, key[0], top[0].Value);
        yield return LiveScene(app, key, top);
        string recorded = null;
        int rendered = 0;
        string k2 = key[0];
        var t2 = top[0].Value;
        Action<HS2Next.Api.Plugins.CaptureInfo> onRendered = info =>
        {
            if (info.Kind != HS2Next.Api.Plugins.CaptureKind.Record) return;
            rendered++;
            if (rendered == 60) recorded = StateSha(app, k2, t2);
        };
        HS2Next.Screenshots.CaptureEvents.Rendered += onRendered;
        string folder = "record/cloth_ek8";
        try
        {
            yield return PCall(app, new { cmd = "record.start", path = folder, width = 64, height = 36, fps = 60, frames = 60, overwrite = true });
            yield return PCall(app, new { cmd = "scene.pause", paused = false });
            for (int i = 0; i < 600 && recorded == null; i++) yield return PFrames(1);
            yield return PCall(app, new { cmd = "scene.pause", paused = true });
            for (int i = 0; i < 300; i++)
            {
                yield return PCall(app, new { cmd = "record.status" });
                if (pLast?.Value<bool?>("recording") == false && (pLast?.Value<int?>("written") ?? 0) >= 60) break;
                yield return PFrames(5);
            }
        }
        finally { HS2Next.Screenshots.CaptureEvents.Rendered -= onRendered; }
        Check("scene.step {n: 60} equals 60 recorded frames bit for bit", recorded != null && recorded == stepped, $"step {stepped}, recording {recorded ?? "not reached"} ({rendered} frames rendered)");
        // the recording's frames: never opened, deleted
        try
        {
            var dir = Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "cloth", "play_out", folder.Replace('/', Path.DirectorySeparatorChar));
            if (Directory.Exists(dir) && !new DirectoryInfo(dir).Attributes.HasFlag(FileAttributes.ReparsePoint))
                foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
        }
        catch (Exception e) { Info("the recording's files were not deleted: " + e.Message); }
        yield return PCall(app, new { cmd = "scene.new" });
    }

    static IEnumerator Play_B_Floor()
    {
        if (!POpen("EC9", "the map floor: a sheet dropped onto the patch rests at the query's height")) yield break;
        var ready = new bool[1];
        yield return WaitApp(ready);
        var app = AppCore.Current;
        if (!ready[0] || app == null) { Check("the app", false); yield break; }
        yield return PCall(app, new { cmd = "scene.new" });
        yield return PCall(app, new { cmd = "chara.load", path = femaleRel, sex = "female" });
        string k = Key(pLast);
        yield return PCall(app, new { cmd = "chara.anime", key = k, group = 19, category = 0, no = 0, time = 0.2f, speed = 0f });
        yield return PFrames(2);
        var rows = app.Services.Db.Maps.All.Take(50).ToList();
        int loaded = 0, held = 0;
        double worst = 0, leastDrop = double.MaxValue;
        var misses = new List<string>();
        foreach (var row in rows)
        {
            yield return PCall(app, new { cmd = "map.load", @ref = row.Key.ToString(), wait = true }, 240);
            if (!POk || (string)pLast["state"] != "Loaded") continue;
            loaded++;
            yield return PFrames(2);
            var r = app.Runtime.FindChara(k);
            var hips = r.Context.BodyBones["cf_J_Hips"].position;
            var q = MapSurface.Of(app.Runtime);
            // a 9 x 9 sheet beside her, 1 unit above the surface the floor patch reads under it: the patch reads downward from the sheet bounds'
            // top + 1 (ClothFloor.Build), so the start and the comparison are asked from that origin (the lead's ruling after scottishhome, whose
            // query from her hips + 2 found a surface 11.7 above her feet and the sheet started under another one)
            float cx = hips.x + 1.5f, cz = hips.z;
            var size = new Vector3(1.2f, 0.2f, 1.2f);
            float sy = hips.y, y0 = float.NaN;
            for (int it = 0; it < 8; it++)
            {
                float fromY = sy + size.y * 0.5f + ClothFloor.Margin;
                if (!q.Surface(new Vector3(cx, fromY, cz), out var hit, 0f, 60f)) { y0 = float.NaN; break; }
                y0 = hit.Height;
                if (Math.Abs(sy - (y0 + 1f)) < 1e-4f) break;
                sy = y0 + 1f;
            }
            if (float.IsNaN(y0)) { misses.Add(row.Key + " no height"); continue; }
            var floor = new ClothFloor();
            var centre = new Vector3(cx, y0 + 1f, cz);
            float origin = centre.y + size.y * 0.5f + ClothFloor.Margin;
            floor.Build(app.Runtime, r, new Bounds(centre, size), SceneClothWorld.FloorMap);
            if (!floor.On || floor.Source != "map") { misses.Add(row.Key + " patch " + floor.Source); continue; }
            var (v, idx) = Grid(9, 0.1f, (float3)centre - new float3(0.4f, 0f, 0.4f));
            var m = new ClothMeshData
            {
                Vertices = new NativeArray<float3>(v.ToArray(), Allocator.TempJob), Indices = new NativeArray<int>(idx.ToArray(), Allocator.TempJob),
                BoneIndex = new NativeArray<int4>(v.Count, Allocator.TempJob), BoneWeight = new NativeArray<float4>(Enumerable.Repeat(new float4(1, 0, 0, 0), v.Count).ToArray(), Allocator.TempJob),
                SkinMatrices = new NativeArray<float4x4>(new[] { float4x4.identity }, Allocator.TempJob),
            };
            var col = new ClothCollision();
            ClothSim sim = null;
            try
            {
                sim = new ClothSim(ClothGraph.Build(m, ClothBuildOptions.Defaults));
                sim.State.SetMaxDistance(100f);
                floor.Apply(col);
                var prm = ClothParams.Defaults;
                for (int s = 0; s < 240; s++) sim.Step(col, prm);
                float low = float.MaxValue; int at = 0;
                for (int i = 0; i < sim.State.Count; i++)
                    if (sim.State.X[i].y < low) { low = sim.State.X[i].y; at = i; }
                var p = sim.State.X[at];
                q.Surface(new Vector3(p.x, origin, p.z), out var h2, 0f, 60f);
                double err = Math.Abs(low - (h2.Height + prm.Thickness * 0.5f));
                worst = Math.Max(worst, err);
                leastDrop = Math.Min(leastDrop, centre.y - low);
                if (err <= 0.02) held++;
                else misses.Add($"{row.Key} rests {G(low)} against {G(h2.Height)}");
            }
            finally
            {
                sim?.Dispose(); col.Dispose();
                m.Vertices.Dispose(); m.Indices.Dispose(); m.BoneIndex.Dispose(); m.BoneWeight.Dispose(); m.SkinMatrices.Dispose();
            }
        }
        Measure($"EC9 {loaded} of {rows.Count} maps loaded, {held} rest within 0.02 (worst {G(worst)}, least drop {G(leastDrop)})" + (misses.Count > 0 ? "; " + string.Join("; ", misses.Take(10)) : ""));
        Check($"on every map that loads the dropped sheet rests within 0.02 of the query's height (present: the drop {G(leastDrop)} > 0.5)", loaded > 0 && held == loaded && leastDrop > 0.5, $"{held} of {loaded}");
        yield return PCall(app, new { cmd = "scene.new" });
    }

    // flat at the origin, no static batch expected (a static batch cannot follow a map's pose): the movable maps of RagdollTest's RB8m
    static readonly string[] LiveFloorMaps = { "illusion.hs2#26", "illusion.hs2#21", "illusion.hs2#25", "illusion.hs2#33", "illusion.hs2#15", "illusion.hs2#31" };

    static IEnumerator Play_B2_LiveFloor()
    {
        if (!POpen("EC13", "the live floor follows the map under a still character: a finished map load and a moved map are read again")) yield break;
        var ready = new bool[1];
        yield return WaitApp(ready);
        var app = AppCore.Current;
        if (!ready[0] || app == null) { Check("the app", false); yield break; }
        var key = new string[1];
        var top = new ClothGarmentKey?[1];
        yield return LiveScene(app, key, top);
        if (!Check("BR-Chan's top as a live instance", top[0] != null)) yield break;
        var rt = app.Runtime;
        var c = rt.GetPart<ClothPart>().CharaState(key[0]);
        var f = c.LiveFloor;
        // the scene is paused: the live step is the stage's, called here (as EK8 does)
        c.StepLive(0.05f);
        string before = f.Source;
        string map = null;
        var mapPart = rt.GetPart<MapRealization>();
        foreach (var candidate in LiveFloorMaps)
        {
            yield return PCall(app, new { cmd = "map.load", @ref = candidate, wait = true }, 240);
            if (!POk || (string)pLast["state"] != "Loaded") continue;
            for (int i = 0; i < 120 && mapPart.IsBusy; i++) yield return PFrames(1);
            if (mapPart.StaticBatchedRenderers > 0) { Info($"{candidate}: {mapPart.StaticBatchedRenderers} static-batched renderers"); continue; }
            map = candidate;
            break;
        }
        if (!Check("a map with no static batch loads", map != null)) { yield return PCall(app, new { cmd = "scene.new" }); yield break; }
        // a candidate passed over may have loaded: the patch is read from the map that stands now
        int r0 = f.Reads;
        c.StepLive(0.05f);
        Check($"a finished map load reads the live floor again, from the map (present: before the map {before})", before == "feet" && f.Reads == r0 + 1 && f.Source == "map",
              $"{f.Reads - r0} reads, source {f.Source}");
        int cx = f.Dims.x / 2, cz = f.Dims.y / 2;
        float h0 = f.Heights != null && f.Dims.x > 1 ? f.Heights[cz * f.Dims.x + cx] : float.NaN;
        var origin0 = f.Origin;
        // the map lowered by 1 (a raised surface would start above the patch's query, which reads down from the garment's top + 1)
        const float Drop = 1f;
        yield return PCall(app, new { cmd = "map.set", pos = new[] { 0f, -Drop, 0f } });
        Check("map.set moves the map", POk, Short(pLastText));
        yield return PFrames(3);
        for (int i = 0; i < 120 && mapPart.IsBusy; i++) yield return PFrames(1);
        int r1 = f.Reads;
        c.StepLive(0.05f);   // the move is seen: a moving map is not read yet
        int moving = f.Reads - r1;
        c.StepLive(0.05f);   // the map held still: read once
        int still = f.Reads - r1;
        float h1 = f.Heights != null && f.Dims.x > 1 && f.Origin.Equals(origin0) ? f.Heights[cz * f.Dims.x + cx] : float.NaN;
        Check("a moved map is read again once, on the first look it held still, its height under the patch's centre 1 lower within 0.01",
              moving == 0 && still == 1 && f.Source == "map" && Math.Abs(h0 - h1 - Drop) <= 0.01f, $"reads {moving} then {still}, height {h0:F3} to {h1:F3}, source {f.Source}");
        yield return PCall(app, new { cmd = "map.set", pos = new[] { 0f, 0f, 0f } });
        yield return PCall(app, new { cmd = "scene.new" });
    }

    static (List<float3> v, List<int> idx) Grid(int n, float d, float3 origin)
    {
        var v = new List<float3>();
        var idx = new List<int>();
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) v.Add(origin + new float3(x * d, 0f, z * d));
        for (int z = 0; z < n - 1; z++)
            for (int x = 0; x < n - 1; x++)
            {
                int a = z * n + x, b = a + 1, c = a + n, e = c + 1;
                idx.AddRange(new[] { a, c, b, b, c, e });
            }
        return (v, idx);
    }

    static IEnumerator Play_C_SaveLoad()
    {
        if (!POpen("EL9", "a scene with a live garment saved and loaded in the app gives the same next 600 live frames")) yield break;
        var ready = new bool[1];
        yield return WaitApp(ready);
        var app = AppCore.Current;
        if (!ready[0] || app == null) { Check("the app", false); yield break; }
        var key = new string[1];
        var top = new ClothGarmentKey?[1];
        yield return LiveScene(app, key, top);
        if (!Check("BR-Chan's top as a live instance", top[0] != null)) yield break;
        yield return PCall(app, new { cmd = "chara.motion", key = key[0], paused = true });
        yield return PCall(app, new { cmd = "scene.save", name = "cloth_el9", overwrite = true, thumb = "placeholder", clock = "2026-11-10T00:00:00Z" });
        string path = (string)pLast?["path"];
        var shas = new List<string>();
        var starts = new List<string>();
        for (int pass = 0; pass < 2; pass++)
        {
            yield return PCall(app, new { cmd = "scene.load", path });
            // the pause in the frame of the load's reply, before any live frame (scene.load resets the pause; a bridge call would land a frame later,
            // and frames of real time are not what 11.2 promises to repeat)
            app.Runtime.SetPaused(true);
            string k = app.Runtime.Charas().First().NodeId;
            starts.Add(StateSha(app, k, top[0].Value));
            yield return PFrames(3);
            yield return PCall(app, new { cmd = "chara.motion", key = k, paused = false });
            yield return PFrames(3);
            yield return PCall(app, new { cmd = "scene.step", n = 600, dt = Dt }, 600);
            shas.Add(StateSha(app, k, top[0].Value));
        }
        Info("the loads' first frames (paused at the reply): " + string.Join(" ", starts) + "; after 600 stepped frames: " + string.Join(" ", shas));
        Check($"two loads give the same particles after 600 live frames (present: both start equal, {string.Join(" / ", starts)})",
              starts.Count == 2 && starts[0] == starts[1] && starts[0] != "none" && shas.Count == 2 && shas[0] == shas[1] && shas[0] != "none", string.Join(" ", shas));
        yield return PCall(app, new { cmd = "scene.new" });
    }
}
