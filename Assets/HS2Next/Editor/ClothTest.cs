// ClothTest (Phase 7.1): the cloth and hair foundation at run time on the clothed targets of Tools/targets.json (BR-Chan, HERO107), by numbers.
//   ClothTest.Run      headless, edit mode (AppCore.ForTests hosts, frames pumped by hand); report Spike/out/cloth/cloth_report.txt
// The checks live in partial files of this class found by name: a static method named Headless_<part>() (no arguments) is a part of Run; the parts run in ordinal
// order of their names and open their groups with Group(id, title, action). -only ER1+EJ4 runs those groups. Every row prints Burst's state and a positive
// control job's managed flag (the kernel's jobs compile synchronously, so the Editor rows run Burst code).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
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
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static partial class ClothTest
{
    public const float Dt = 1f / 60f;
    /// <summary>The play row's port.</summary>
    public const int PlayPort = 17989;
    public const ulong DefaultSeed = 0x71c10700UL;
    public const string TopRenderer = "o_top_h2main_2_t_a";
    public static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "cloth");
    static string Report => Arg("-report") ?? Path.Combine(OutDir, "cloth_report.txt");

    static StringBuilder rep;
    static int passes, fails, warns;
    static string current = "";
    static readonly Dictionary<string, (int pass, int fail)> perGroup = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
    static readonly List<string> measurements = new List<string>();
    static TestOnly only;

    static RuntimeServices services;
    static TestTargets targets;
    static string femaleRel, maleRel;

    // ------------------------------------------------------------ report

    static string Arg(string name)
    {
        var a = TestArgs.Get();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    static void Info(string s) => rep.AppendLine("   " + s);
    static void Warn(string s) { warns++; rep.AppendLine($"WARN  [{current}] {s}"); }
    static void Measure(string s) { measurements.Add(s); Info(s); }

    static bool Check(string name, bool ok, string detail = "")
    {
        rep.AppendLine($"{(ok ? "PASS" : "FAIL")}  [{current}] {name}{(string.IsNullOrEmpty(detail) ? "" : "  " + detail)}");
        if (ok) passes++; else fails++;
        perGroup.TryGetValue(current, out var v);
        perGroup[current] = ok ? (v.pass + 1, v.fail) : (v.pass, v.fail + 1);
        return ok;
    }

    static bool Want(string id) => only == null || only.Contains(id);

    static void Group(string id, string title, Action a)
    {
        if (!Want(id)) return;
        current = id;
        rep.AppendLine();
        rep.AppendLine($"== {id} {title}");
        var sw = Stopwatch.StartNew();
        try { a(); }
        catch (Exception e) { Check("exception", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        Info($"({sw.Elapsed.TotalSeconds:F1} s)");
    }

    static string Short(string s) => s == null ? "null" : s.Length > 400 ? s.Substring(0, 400) + "..." : s;
    static string F(double v, int d = 4) => v.ToString("F" + d, System.Globalization.CultureInfo.InvariantCulture);
    static string G(double v) => v.ToString("G6", System.Globalization.CultureInfo.InvariantCulture);

    static void Begin()
    {
        rep = new StringBuilder(); passes = fails = warns = 0; perGroup.Clear(); measurements.Clear();
        var o = Arg("-only");
        only = TestOnly.Of(o == null ? null : o.Split(',', '+').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
        Directory.CreateDirectory(OutDir);
    }

    static void End(string path, Stopwatch sw, string title)
    {
        if (only?.Unknown.Count > 0) { current = "-only"; Check(TestOnly.CheckName, false, only.UnknownText); }
        var sum = new StringBuilder();
        sum.AppendLine($"SUMMARY: {passes} PASS, {fails} FAIL ({warns} WARN, {sw.Elapsed.TotalSeconds:F0} s)");
        foreach (var kv in perGroup.OrderBy(k => k.Key, StringComparer.Ordinal)) sum.AppendLine($"  {kv.Key}: {kv.Value.pass} pass, {kv.Value.fail} fail");
        if (measurements.Count > 0) { sum.AppendLine("measurements:"); foreach (var m in measurements) sum.AppendLine("  " + m); }
        sum.AppendLine(title);
        rep.Insert(0, sum.ToString());
        File.WriteAllText(path, rep.ToString(), new UTF8Encoding(false));
    }

    static List<MethodInfo> Parts(string prefix, Type returns) =>
        typeof(ClothTest).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(m => m.Name.StartsWith(prefix, StringComparison.Ordinal) && m.GetParameters().Length == 0 && m.ReturnType == returns)
            .OrderBy(m => m.Name, StringComparer.Ordinal).ToList();

    static string Load()
    {
        try
        {
            using var p = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            p.NextValue(); System.Threading.Thread.Sleep(200);
            float cpu = p.NextValue();
            return $"cpu {cpu:F0} % (free RAM: the runner's log)";
        }
        catch (Exception e) { return "load unknown (" + e.GetType().Name + ")"; }
    }

    // ------------------------------------------------------------ headless (ClothTest.Run)

    public static void Run()
    {
        Begin();
        var sw = Stopwatch.StartNew();
        var head = new StringBuilder();
        int frameMs = ClothPart.SettleFrameMs;
        var makeScene = RagdollWorld.MakeScene;
        var freeScene = RagdollWorld.FreeScene;
        RagdollWorld.MakeScene = () => EditorSceneManager.NewPreviewScene();
        RagdollWorld.FreeScene = s => EditorSceneManager.ClosePreviewScene(s);
        try
        {
            services = SceneRuntimeTest.NewServices(head);
            LoadTargets();
            rep.AppendLine($"ClothTest (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}); {Load()}");
            rep.AppendLine($"Burst: BurstCompiler.IsEnabled {Unity.Burst.BurstCompiler.IsEnabled}, the kernel's probe job managed flag {ClothBurst.ProbeManaged()}, the control job without the attribute {ClothBurst.ProbeManagedControl()}; ClothPart.BurstEnabled {ClothPart.BurstEnabled}");
            rep.Append(head);
            var parts = Parts("Headless_", typeof(void));
            Info("parts: " + string.Join(", ", parts.Select(p => p.Name.Substring("Headless_".Length))));
            foreach (var p in parts)
            {
                current = p.Name;
                try { p.Invoke(null, null); }
                catch (TargetInvocationException e) { Check("part " + p.Name, false, e.InnerException?.ToString() ?? e.ToString()); }
                catch (Exception e) { Check("part " + p.Name, false, e.ToString()); }
            }
        }
        catch (Exception e) { current = "run"; Check("run (exception)", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        ClothPart.SettleFrameMs = frameMs;
        RagdollWorld.MakeScene = makeScene;
        RagdollWorld.FreeScene = freeScene;
        End(Report, sw, "ClothTest.Run (headless)");
        HS2Next.Motion.Face.FaceSetup.Seed = null;
        services?.Catalog?.UnloadAll();
        Debug.Log($"CLOTH TEST DONE: {passes} PASS, {fails} FAIL");
        if (fails > 0) TestExit.Exit(1);
    }

    static void LoadTargets()
    {
        targets = TestTargets.Load(Arg("-targets"));
        femaleRel = RelToCards(targets.visual.female);
        maleRel = RelToCards(targets.visual.male);
    }

    static string RelToCards(string rel)
    {
        if (string.IsNullOrEmpty(rel)) return rel;
        foreach (var pre in new[] { "chara/female/", "chara/male/" })
            if (rel.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) return rel.Substring(pre.Length);
        return rel;
    }

    // ------------------------------------------------------------ hosts

    sealed class Host
    {
        public AppCore App;
        public SceneRuntime Rt => App.Runtime;
        public SceneSession Session => App.Session;
        public ClothPart Part => App.Runtime.GetPart<ClothPart>();
        public string LastText;

        public JObject Call(object request)
        {
            string json = request is string s ? s : JsonConvert.SerializeObject(request);
            LastText = App.Call(json);
            return JObject.Parse(LastText);
        }

        public JObject Ok(object request, string what)
        {
            var r = Call(request);
            if (r.Value<bool?>("ok") != true) Check(what, false, Short(LastText));
            return r;
        }

        public void Frames(int n, float dt = Dt)
        {
            for (int i = 0; i < n; i++) App.Frame(dt);
        }

        public void Dispose() { try { App?.Dispose(); } catch (Exception e) { Warn("host dispose threw: " + e); } }
    }

    static string UserDataDir => Path.Combine(OutDir, "userdata");
    static string OutputDir => Path.Combine(OutDir, "out");

    static Host NewHost(ulong seed = DefaultSeed)
    {
        HS2Next.Motion.Face.FaceSetup.Seed = 0x5eed;
        var s = AppSettings.Defaults(Array.Empty<string>());
        s.Content = CardResolveTest.Settings;
        s.UserData = UserDataDir;
        s.Bridge.OutputDir = OutputDir;
        var o = services.NewSessionOptions();
        o.Ids = new CountingIdSource(seed);
        return new Host { App = AppCore.ForTests(services, s, null, o) };
    }

    static string Key(JObject r) => (string)r?["key"] ?? (string)r?["added"]?[0]?["key"];

    static string LoadChara(Host h, string rel, string sex, string what, bool physics = true)
    {
        var k = Key(h.Ok(new { cmd = "chara.load", path = rel, sex }, what));
        if (!physics) h.Ok(new { cmd = "chara.motion", key = k, physics = false }, what + ": physics off");
        return k;
    }

    static string BrChan(Host h, bool physics = true) => LoadChara(h, femaleRel, "female", "chara.load BR-Chan", physics);
    static string Hero(Host h, bool physics = true) => LoadChara(h, maleRel, "male", "chara.load HERO107", physics);

    /// <summary>The idle row at a fixed moment, standing still unless a speed is given.</summary>
    static void Idle(Host h, string k, float time = 0.5f, float speed = 0f)
    {
        h.Ok(new { cmd = "chara.anime", key = k, group = 19, category = 0, no = 0, time, speed }, "the idle row");
        h.Frames(3);
    }

    static void Place(Host h, string id, Vector3 pos, Vector3 rot = default)
    {
        h.Session.Set(id, "transform.pos", new Vec3(pos.x, pos.y, pos.z));
        h.Session.Set(id, "transform.rot", new Vec3(rot.x, rot.y, rot.z));
        h.Rt.ApplyNow();
    }

    // ------------------------------------------------------------ cloth blocks

    static CharaCloth BlockOf(Host h, string k) => ((CharaNodeState)h.Rt.Model.Find(k).State).Cloth;

    /// <summary>A change of a character's cloth block (no history unless <paramref name="record"/>), applied at once.</summary>
    static CommandResult Edit(Host h, string k, Func<CharaCloth, string> change, bool record = false, string label = ClothEditCommand.LabelCloth)
    {
        var b = BlockOf(h, k).Clone();
        string why = change(b);
        if (why != null) { Check("the cloth block", false, why); return null; }
        var r = h.Session.Commands.Execute(new ClothEditCommand(k, b, label), record ? ExecuteOptions.From(CommandSource.User) : ExecuteOptions.NotRecorded);
        if (!r.Ok) Check("the cloth block's edit", false, r.Code + ": " + r.Message);
        h.Rt.ApplyNow();
        return r;
    }

    /// <summary>The worn renderer of a part: by name when given, else the one with the most vertices.</summary>
    static ClothWornRenderer Worn(Host h, string k, string part, string renderer = null)
    {
        h.Rt.ApplyNow();
        var worn = h.Part.Worn(k);
        var p = worn?.FirstOrDefault(x => ClothPartKeys.Same(x.Part, part));
        if (p == null || p.Renderers.Count == 0) return null;
        return renderer != null ? p.Renderers.FirstOrDefault(x => x.Renderer == renderer) : p.Renderers.Where(x => x.Readable).OrderByDescending(x => x.Vertices).FirstOrDefault();
    }

    /// <summary>A worn part as cloth (still or live); the garment key, or null.</summary>
    static ClothGarmentKey? Use(Host h, string k, string part, string mode = ClothPartEntry.ModeStill, string renderer = null, bool record = false)
    {
        var w = Worn(h, k, part, renderer);
        if (w == null) { Check("a worn renderer on " + part, false, "none"); return null; }
        var key = w.Key;
        var r = Edit(h, k, b => ClothEdits.Use(b, key, mode, null, out string why) == null ? why : null, record);
        return r != null && r.Ok ? key : (ClothGarmentKey?)null;
    }

    static void Unuse(Host h, string k, string part, bool record = false) => Edit(h, k, b => { ClothEdits.Unuse(b, part); return null; }, record);

    static void UseChains(Host h, string k, string part)
    {
        var p = h.Part.Worn(k)?.FirstOrDefault(x => ClothPartKeys.Same(x.Part, part));
        Edit(h, k, b => ClothEdits.UseChain(b, part, p?.Ref ?? "", out string why) == null ? why : null);
    }

    static ClothInstance Inst(Host h, string k, ClothGarmentKey key) => h.Part.CharaState(k)?.Instances.FirstOrDefault(i => i.Key.Equals(key));

    /// <summary>A settle run to its end (frames pumped, at most <paramref name="maxFrames"/>).</summary>
    static ClothRun SettleNow(Host h, string k, IReadOnlyList<ClothGarmentKey> keys, int? steps, ExecuteOptions o, int maxFrames = 20000)
    {
        var run = h.Part.Settle(k, keys, steps, o);
        int f = 0;
        while (!run.Done && f++ < maxFrames) h.Frames(1);
        if (!run.Done) Check("the settle ended within " + maxFrames + " frames", false);
        return run;
    }

    static string Res(ClothRun r) => r == null ? "null" : r.ErrorCode != null ? r.ErrorCode + ": " + r.Error :
        string.Join("; ", r.Results.Select(x => $"{x.Key.Renderer}: {x.Steps} steps, settled {x.Settled}, {F(x.Ms, 0)} ms, max move {G(x.MaxMove)}"));

    /// <summary>Bits of a mesh's positions, normals and tangents.</summary>
    static ulong MeshHash(Mesh m)
    {
        ulong h = 1469598103934665603UL;
        void Add(float f) { unchecked { h ^= (uint)BitConverter.SingleToInt32Bits(f); h *= 1099511628211UL; } }
        foreach (var v in m.vertices) { Add(v.x); Add(v.y); Add(v.z); }
        foreach (var v in m.normals) { Add(v.x); Add(v.y); Add(v.z); }
        foreach (var v in m.tangents) { Add(v.x); Add(v.y); Add(v.z); Add(v.w); }
        return h;
    }

    /// <summary>The world positions of a renderer's mesh skinned on the CPU (the renderer's blended matrix), as Unity draws them.</summary>
    static Vector3[] Skinned(SkinnedMeshRenderer r)
    {
        var m = r.sharedMesh;
        var v = m.vertices; var bw = m.boneWeights; var bp = m.bindposes; var b = r.bones;
        var mats = new Matrix4x4[bp.Length];
        for (int i = 0; i < bp.Length; i++) mats[i] = i < b.Length && b[i] ? b[i].localToWorldMatrix * bp[i] : Matrix4x4.zero;
        var o = new Vector3[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var w = bw[i];
            var mm = new Matrix4x4();
            for (int k = 0; k < 16; k++)
                mm[k] = w.weight0 * mats[w.boneIndex0][k] + w.weight1 * mats[w.boneIndex1][k] + w.weight2 * mats[w.boneIndex2][k] + w.weight3 * mats[w.boneIndex3][k];
            o[i] = mm.MultiplyPoint3x4(v[i]);
        }
        return o;
    }
}
