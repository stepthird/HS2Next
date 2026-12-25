// UndressTest (Phase 7.3): undressing, tearing and grabbing at run time on the clothed targets of Tools/targets.json
// (BR-Chan, HERO107) and the trial outfit of 17.6, by numbers.
//   UndressTest.Run        headless, edit mode (AppCore.ForTests hosts, frames pumped by hand); report Spike/out/undress/undress_report.txt
//   UndressTest.RunRender  graphics edit mode (-syncShaders), images in memory only; report Spike/out/undress/undress_render_report.txt
// The checks live in partial files of this class found by name: a static method named Headless_<part>() (no arguments) is a part of Run, Render_<part>() of
// RunRender; the parts run in ordinal order of their names and open their groups with Group(id, title, action). -only OD1+OB1 runs those groups. Every row
// prints Burst's state and a positive control job's managed flag. Burst jobs are awaited by real time (pump a frame, sleep 1 ms, cap 120 s). Nothing is
// viewed: every result is a number; a pose or drape that exposes the body is judged by numbers and the mosaic rows only.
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

public static partial class UndressTest
{
    public const float Dt = 1f / 60f;
    public const ulong DefaultSeed = 0x73d20700UL;
    public const string TopRenderer = "o_top_h2main_2_t_a", BottomRenderer = "o_bot_h2mcon_a", HeroTopRenderer = "o_top_01_cm";
    public static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "undress");
    static string Report => Arg("-report") ?? Path.Combine(OutDir, "undress_report.txt");
    static string RenderReport => Arg("-report") ?? Path.Combine(OutDir, "undress_render_report.txt");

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
    static string V(Vector3 v, int d = 3) => "(" + F(v.x, d) + ", " + F(v.y, d) + ", " + F(v.z, d) + ")";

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
        typeof(UndressTest).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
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

    static void RunParts(string prefix)
    {
        var parts = Parts(prefix, typeof(void));
        Info("parts: " + string.Join(", ", parts.Select(p => p.Name.Substring(prefix.Length))));
        foreach (var p in parts)
        {
            current = p.Name;
            try { p.Invoke(null, null); }
            catch (TargetInvocationException e) { Check("part " + p.Name, false, e.InnerException?.ToString() ?? e.ToString()); }
            catch (Exception e) { Check("part " + p.Name, false, e.ToString()); }
        }
    }

    // ------------------------------------------------------------ the rows

    /// <summary>Headless, edit mode.</summary>
    public static void Run() => RunRow("Headless_", Report, "UndressTest.Run (headless)");

    /// <summary>Graphics edit mode (images in memory only).</summary>
    public static void RunRender() => RunRow("Render_", RenderReport, "UndressTest.RunRender (graphics)");

    static void RunRow(string prefix, string report, string title)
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
            rep.AppendLine($"UndressTest (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}); {Load()}");
            rep.AppendLine($"Burst: BurstCompiler.IsEnabled {Unity.Burst.BurstCompiler.IsEnabled}, the kernel's probe job managed flag {ClothBurst.ProbeManaged()}, the control job without the attribute {ClothBurst.ProbeManagedControl()}; ClothPart.BurstEnabled {ClothPart.BurstEnabled}");
            rep.Append(head);
            RunParts(prefix);
        }
        catch (Exception e) { current = "run"; Check("run (exception)", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        ClothPart.SettleFrameMs = frameMs;
        RagdollWorld.MakeScene = makeScene;
        RagdollWorld.FreeScene = freeScene;
        End(report, sw, title);
        HS2Next.Motion.Face.FaceSetup.Seed = null;
        services?.Catalog?.UnloadAll();
        Debug.Log($"UNDRESS TEST DONE: {passes} PASS, {fails} FAIL");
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
        public StudioOps Ops => new StudioOps(App.Runtime);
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

        /// <summary>Frames until <paramref name="done"/> holds, by real time (a frame, then 1 ms; at most <paramref name="capSeconds"/>). The frames pumped.</summary>
        public int Until(Func<bool> done, double capSeconds = 120)
        {
            var sw = Stopwatch.StartNew();
            int f = 0;
            while (!done() && sw.Elapsed.TotalSeconds < capSeconds)
            {
                App.Frame(Dt);
                f++;
                System.Threading.Thread.Sleep(1);
            }
            return f;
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
        if (!physics) h.Ok(new { cmd = "chara.motion", key = k, physics = false, look = false }, what + ": physics and look off");
        return k;
    }

    static string BrChan(Host h, bool physics = true) => LoadChara(h, femaleRel, "female", "chara.load BR-Chan", physics);
    static string Hero(Host h, bool physics = true) => LoadChara(h, maleRel, "male", "chara.load HERO107", physics);

    /// <summary>The idle row at a fixed moment, standing still unless a speed is given.</summary>
    static void Idle(Host h, string k, float time = 0f, float speed = 0f)
    {
        h.Ok(new { cmd = "chara.anime", key = k, group = 19, category = 0, no = 0, time, speed }, "the idle row");
        h.Frames(3);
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
        if (!r.Ok && r.Status != CommandStatus.NoOp) Check("the cloth block's edit", false, r.Code + ": " + r.Message);
        h.Rt.ApplyNow();
        return r;
    }

    /// <summary>The worn renderer of a part: by name when given, else the readable one with the most vertices.</summary>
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

    static ClothInstance Inst(Host h, string k, ClothGarmentKey key) => h.Part.CharaState(k)?.Instances.FirstOrDefault(i => i.Key.Equals(key));

    /// <summary>The character's body field at the pose now (0.05), waited for by real time; null when it failed.</summary>
    static BodyField BakeField(Host h, string k)
    {
        var run = h.Part.Bake(k, 0.05f);
        h.Until(() => run.Done);
        if (run.ErrorCode != null) { Check("the body field", false, run.ErrorCode + ": " + run.Error); return null; }
        return h.Part.CharaState(k)?.Field;
    }

    /// <summary>The bits of a float array (FNV-1a 64).</summary>
    static ulong Bits(IEnumerable<float> fs)
    {
        ulong hsh = 1469598103934665603UL;
        foreach (var f in fs) unchecked { hsh ^= (uint)BitConverter.SingleToInt32Bits(f); hsh *= 1099511628211UL; }
        return hsh;
    }

    static ulong Bits(IEnumerable<Vector3> vs) => Bits(vs.SelectMany(v => new[] { v.x, v.y, v.z }));
}
