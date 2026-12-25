// ChainTest (Phase 7.4): hair, skirt and accessory chains under hair physics at run time on the clothed targets of
// Tools/targets.json (BR-Chan, HERO107) and the chain-rich variant (BR-Chan with the pleated skirt illusion.hs2#4 and the back hair «Straight2»), by numbers.
//   ChainTest.Run        headless, edit mode (AppCore.ForTests hosts, frames pumped by hand); report Spike/out/chain/chain_report.txt
//   ChainTest.RunCensus  headless: IL1, the neighbour rule over every census part built from the install's bundles (a -Full row)
// The checks live in partial files of this class found by name: a static method named Headless_<part>() (no arguments) is a part of Run; the parts run in
// ordinal order of their names and open their groups with Group(id, title, action). -only IL2+IJ1 runs those groups. No image of a character is written.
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
using HS2Next.Motion.DynamicBones;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static partial class ChainTest
{
    public const float Dt = 1f / 60f;
    public const ulong DefaultSeed = 0x74c4a1e0UL;
    /// <summary>The chain-rich variant (spec 4.1): the most-used skirt and the census's heaviest hair.</summary>
    public const string PleatSkirt = "illusion.hs2#4", Straight2 = ".0.k1t0k1tn.HAIR.Straight2#6660012", VanillaBackHair = "illusion.hs2#0";
    public static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "chain");
    static string Report => Arg("-report") ?? Path.Combine(OutDir, "chain_report.txt");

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
        typeof(ChainTest).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(m => m.Name.StartsWith(prefix, StringComparison.Ordinal) && m.GetParameters().Length == 0 && m.ReturnType == returns)
            .OrderBy(m => m.Name, StringComparer.Ordinal).ToList();

    static string Load()
    {
        try
        {
            using var p = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            p.NextValue(); System.Threading.Thread.Sleep(200);
            float cpu = p.NextValue();
            return $"cpu {cpu:F0} %";
        }
        catch (Exception e) { return "load unknown (" + e.GetType().Name + ")"; }
    }

    // ------------------------------------------------------------ headless (ChainTest.Run)

    public static void Run()
    {
        Begin();
        var sw = Stopwatch.StartNew();
        var head = new StringBuilder();
        var makeScene = RagdollWorld.MakeScene;
        var freeScene = RagdollWorld.FreeScene;
        RagdollWorld.MakeScene = () => EditorSceneManager.NewPreviewScene();
        RagdollWorld.FreeScene = s => EditorSceneManager.ClosePreviewScene(s);
        try
        {
            services = SceneRuntimeTest.NewServices(head);
            LoadTargets();
            rep.AppendLine($"ChainTest (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}); {Load()}");
            rep.AppendLine($"Burst: BurstCompiler.IsEnabled {Unity.Burst.BurstCompiler.IsEnabled}, the kernel's probe job managed flag {ClothBurst.ProbeManaged()}, the control job without the attribute {ClothBurst.ProbeManagedControl()}");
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
        RagdollWorld.MakeScene = makeScene;
        RagdollWorld.FreeScene = freeScene;
        End(Report, sw, "ChainTest.Run (headless)");
        HS2Next.Motion.Face.FaceSetup.Seed = null;
        services?.Catalog?.UnloadAll();
        Debug.Log($"CHAIN TEST DONE: {passes} PASS, {fails} FAIL");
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

    static string BrChan(Host h) => LoadChara(h, femaleRel, "female", "chara.load BR-Chan");
    static string Hero(Host h) => LoadChara(h, maleRel, "male", "chara.load HERO107");

    /// <summary>The chain-rich variant (spec 4.1): BR-Chan with the pleated skirt and «Straight2».</summary>
    static string ChainRich(Host h)
    {
        var k = BrChan(h);
        h.Ok(new { cmd = "chara.edit.item", key = k, path = "coord.clothes.bottom.item", @ref = PleatSkirt }, "the pleated skirt");
        h.Ok(new { cmd = "chara.edit.item", key = k, path = "chara.hair.back.item", @ref = Straight2 }, "«Straight2»");
        h.Rt.ApplyNow();
        return k;
    }

    /// <summary>An animation of the plain rows (spec 4.1) from time 0 at speed 1 (Idle_00: group 19 category 0 no 0).</summary>
    static void Anime(Host h, string k, int group, int category, int no, float time = 0f, float speed = 1f)
    {
        h.Ok(new { cmd = "chara.anime", key = k, group, category, no, time, speed }, $"the animation {group}/{category}/{no}");
        h.Frames(1);
    }

    static void Idle(Host h, string k, float time = 0.5f, float speed = 0f) => Anime(h, k, 19, 0, 0, time, speed);

    static void Place(Host h, string id, Vector3 pos, Vector3 rot = default)
    {
        h.Session.Set(id, "transform.pos", new Vec3(pos.x, pos.y, pos.z));
        h.Session.Set(id, "transform.rot", new Vec3(rot.x, rot.y, rot.z));
        h.Rt.ApplyNow();
    }

    static CharaCloth BlockOf(Host h, string k) => ((CharaNodeState)h.Rt.Model.Find(k).State).Cloth;

    /// <summary>A part under hair physics through the command (the product's way), applied at once.</summary>
    static JObject HairUse(Host h, string k, string part, bool on = true)
    {
        var r = h.Ok(new { cmd = "hair.use", key = k, part, on }, $"hair.use {part} {on}");
        h.Rt.ApplyNow();
        return r;
    }

    static ClothChara Chara(Host h, string k) => h.Part.CharaState(k);
    static ChainInstance Inst(Host h, string k, string part) => Chara(h, k)?.Chains.FirstOrDefault(c => ClothPartKeys.Same(c.Part, part));
    static DynamicBoneStage Db(Host h, string k) => h.Rt.FindChara(k)?.Motion?.Get<DynamicBoneStage>();

    /// <summary>The worn parts of a character that have chains (canonical keys).</summary>
    static List<string> ChainParts(Host h, string k) => h.Part.Worn(k)?.Where(p => p.Chains > 0).Select(p => p.Part).ToList() ?? new List<string>();

    /// <summary>The largest distance of an instance's particles from their animated places (how far it swings).</summary>
    static double Swing(ChainInstance ch)
    {
        double m = 0;
        if (ch?.State == null) return m;
        for (int i = 0; i < ch.State.Count; i++) m = Math.Max(m, Unity.Mathematics.math.distance(ch.State.X[i], ch.State.A[i]));
        return m;
    }

    static bool SameBits(Quaternion a, Quaternion b) =>
        BitConverter.SingleToInt32Bits(a.x) == BitConverter.SingleToInt32Bits(b.x) && BitConverter.SingleToInt32Bits(a.y) == BitConverter.SingleToInt32Bits(b.y) &&
        BitConverter.SingleToInt32Bits(a.z) == BitConverter.SingleToInt32Bits(b.z) && BitConverter.SingleToInt32Bits(a.w) == BitConverter.SingleToInt32Bits(b.w);

    static bool SameBits(Vector3 a, Vector3 b) =>
        BitConverter.SingleToInt32Bits(a.x) == BitConverter.SingleToInt32Bits(b.x) && BitConverter.SingleToInt32Bits(a.y) == BitConverter.SingleToInt32Bits(b.y) &&
        BitConverter.SingleToInt32Bits(a.z) == BitConverter.SingleToInt32Bits(b.z);

    /// <summary>The angle between two rotations in degrees (double; Quaternion.Angle reads below 0.16 degrees as 0).</summary>
    static double Deg(Quaternion a, Quaternion b)
    {
        double d = Math.Abs((double)a.x * b.x + (double)a.y * b.y + (double)a.z * b.z + (double)a.w * b.w);
        return 2.0 * Math.Acos(Math.Min(1.0, d)) * 180.0 / Math.PI;
    }
}
