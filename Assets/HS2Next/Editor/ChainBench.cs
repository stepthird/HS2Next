// ChainBench (Phase 7.4, 19.2 IB1-IB7; package K): the product kernel on chains without any character.
//   ChainBench.Run [-images] [-only IB1+IB4] [-report <path>]   edit mode, headless; report Spike/out/chain/chain_bench_report.txt,
//   numbers and CSV under Spike/out/chain/bench/; with -images PNG plots of the CSV by Tools/chain_bench_plot.py (chains as lines and dots,
//   primitives as outlines, axes and curves; never a character, a mesh of the game, a texture or a capture), refused while a character is
//   loaded in the process (the guard, ruling 5; its control runs in IB7's line).
// The census sample parts (Step 0's 18 samples, 78 components with two or more particles) are built at run time from the install's bundles
// by their part ref (the prefab at the origin; clothes chains on the body skeleton p_cf_anim by bone name, as the game's copy does); nothing
// extracted is committed. The reference is the HS2-compatible chain (DynamicBoneStage, frame-locked, one step a 60-Hz tick); the product
// chain is ChainSolver at 60 frames a second (8 substeps a frame, the anchors of the frame's end interpolated); A is 7.1's minimal chain
// (ClothGraph.BuildChain, the kernel's cloth step). The root frame is moved rigidly (Step 0's motions: still, a 1-unit shake over 0.15 s,
// a 60-degree turn, a 45-degree nod, a 1-Hz sway, a 5-unit teleport). Numbers only unless -images.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HS2Next;
using HS2Next.Chara;
using HS2Next.ClothKernel;
using HS2Next.Content;
using HS2Next.Motion.DynamicBones;
using HS2Next.Motion;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

public static partial class ChainBench
{
    public static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "chain");
    public static string BenchDir => Path.Combine(OutDir, "bench");
    const float DT = 1f / 60f;

    static StringBuilder rep;
    static int passes, fails, warns;
    static string current = "";
    static readonly Dictionary<string, (int pass, int fail)> perGroup = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
    static readonly List<string> measurements = new List<string>();
    static TestOnly only;
    static readonly List<GameObject> trash = new List<GameObject>();
    static ContentCatalog gd;
    static readonly IFormatProvider IC = CultureInfo.InvariantCulture;

    static string Arg(string name)
    {
        var a = TestArgs.Get();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }
    static bool Flag(string name) => Array.IndexOf(TestArgs.Get(), name) >= 0;

    static void Info(string s) => rep.AppendLine("   " + s);
    static void Measure(string s) { measurements.Add($"[{current}] {s}"); Info(s); }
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
    static string F(double v, int d = 3) => v.ToString("F" + d, IC);
    static string G(double v) => v.ToString("G6", IC);
    static GameObject Keep(GameObject g) { trash.Add(g); return g; }

    static List<MethodInfo> Parts() =>
        typeof(ChainBench).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(m => m.Name.StartsWith("Bench_", StringComparison.Ordinal) && m.GetParameters().Length == 0 && m.ReturnType == typeof(void))
            .OrderBy(m => m.Name, StringComparer.Ordinal).ToList();

    public static void Run()
    {
        rep = new StringBuilder(); passes = fails = warns = 0; perGroup.Clear(); measurements.Clear();
        var o = Arg("-only");
        only = TestOnly.Of(o == null ? null : o.Split(',', '+').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
        Directory.CreateDirectory(BenchDir);
        string report = Arg("-report") ?? Path.Combine(OutDir, "chain_bench_report.txt");
        var sw = Stopwatch.StartNew();
        try
        {
            rep.AppendLine($"ChainBench (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}, {SystemInfo.processorCount} threads; images {(Flag("-images") ? "on" : "off")})");
            rep.AppendLine($"   BurstCompiler.IsEnabled {BurstCompiler.IsEnabled}; kernel probe job managed flag {ClothBurst.ProbeManaged()} (0 = Burst code)");
            var head = new StringBuilder();
            gd = CardResolveTest.BuildDb(head);
            var parts = Parts();
            Info("parts: " + string.Join(", ", parts.Select(p => p.Name.Substring("Bench_".Length))));
            foreach (var p in parts)
            {
                current = p.Name;
                try { p.Invoke(null, null); }
                catch (TargetInvocationException e) { Check("part " + p.Name, false, e.InnerException?.ToString() ?? e.ToString()); }
                catch (Exception e) { Check("part " + p.Name, false, e.ToString()); }
            }
        }
        catch (Exception e) { current = "run"; Check("run (exception)", false, e.ToString()); }
        finally
        {
            foreach (var g in trash) if (g) Object.DestroyImmediate(g);
            trash.Clear();
            CloseGuardHost();
        }
        if (only?.Unknown.Count > 0) { current = "-only"; Check(TestOnly.CheckName, false, only.UnknownText); }
        var sum = new StringBuilder();
        sum.AppendLine($"SUMMARY: {passes} PASS, {fails} FAIL ({warns} WARN, {sw.Elapsed.TotalSeconds:F0} s)");
        foreach (var kv in perGroup.OrderBy(k => k.Key, StringComparer.Ordinal)) sum.AppendLine($"  {kv.Key}: {kv.Value.pass} pass, {kv.Value.fail} fail");
        if (measurements.Count > 0) { sum.AppendLine("measurements:"); foreach (var m in measurements) sum.AppendLine("  " + m); }
        sum.AppendLine("ChainBench.Run (headless)");
        rep.Insert(0, sum.ToString());
        File.WriteAllText(report, rep.ToString(), new UTF8Encoding(false));
        Debug.Log($"CHAIN BENCH DONE: {passes} PASS, {fails} FAIL");
        if (fails > 0) TestExit.Exit(1);
    }

    static partial void CloseGuardHost();

    // ------------------------------------------------------------ the census samples (Step 0's 18; part = category|ref|prefab)

    /// <summary>Step 0's samples: the part and its label, and for the samples Step 0 took one component of, that component's root bone
    /// (null: every component of the part).</summary>
    static readonly (string part, string label, string root)[] Samples =
    {
        ("300|illusion.hs2#0|p_c_hair_b_01_03", "vanilla back hair p_c_hair_b_01_03", null),
        ("300|illusion.hs2#1|p_c_hair_b_02_00", "vanilla back hair p_c_hair_b_02_00", null),
        ("300|illusion.hs2#2|p_c_hair_b_03_01", "vanilla back hair p_c_hair_b_03_01", null),
        ("241|illusion.hs2#4|p_cf_bot_skirt_pleat1", "vanilla skirt p_cf_bot_skirt_pleat1", null),
        ("240|illusion.hs2#1|p_cf_top_onepiece1", "vanilla one-piece p_cf_top_onepiece1", null),
        ("351|illusion.hs2#38|p_acs_ribon00", "ribbon p_acs_ribon00", null),
        ("300|cunihinx.ravensb#630|p_c_hair_b_ravensb", "longest hair strand", "HBN_RMC01"),
        ("300|.0.k1t0k1tn.HAIR.Straight2#6660012|Straight2", "heaviest hair Straight2", null),
        ("301|com.boy2239.hairssf46#46|boy2239hairf46", "heaviest single component", "NPC Head [Head]"),
        ("300|cunihinx.allison#143|p_c_hair_b_allison", "a tree", "hair left d 2"),
        ("352|illusion.hs2#3|p_acs_ear_cristal1", "a zero-length segment", "joint1"),
        ("352|rose.earrings#0|Heart earring", "a scaled bone", "Bone"),
        ("241|sjjpl_top_031-2#385031|sjjpl_top_031", "mod skirt ring", null),
        ("301|illusion.hs2#5|p_c_hair_f_05_00", "front hair in heavy use", null),
        ("302|illusion.hs2#1|p_c_hair_s_01_00", "side hair in heavy use", null),
        ("300|illusion.hs2#11|p_c_hair_b_12_02", "BR-Chan hair:back", null),
        ("301|illusion.hs2#50|p_c_hair_f_37_00", "BR-Chan hair:front", null),
        ("301|illusion.hs2#2|p_c_hair_f_02_00", "HERO107 hair:front", null),
    };

    static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>(StringComparer.Ordinal);
    static GameObject animPrefab;

    /// <summary>The prefab of a sample part from the install (cached), or null with the reason.</summary>
    static GameObject Prefab(string part, out string why)
    {
        why = null;
        if (prefabs.TryGetValue(part, out var p)) return p;
        var f = part.Split('|');
        int cat = int.Parse(f[0], IC);
        var e = gd.GetEntry(cat, ContentId.Parse(f[1]));
        if (e == null) { why = "no list entry " + f[0] + "|" + f[1]; prefabs[part] = null; return null; }
        p = gd.LoadAsset<GameObject>(e, "MainAB", "MainData");
        if (p && p.name != f[2]) { var p2 = gd.LoadAsset<GameObject>(e, "MainAB", "MainData02"); if (p2 && p2.name == f[2]) p = p2; }
        if (!p) why = "prefab not loaded " + e["MainAB"] + "/" + e["MainData"];
        else if (p.name != f[2]) why = "prefab " + p.name + " (the census names " + f[2] + ")";
        prefabs[part] = p;
        return p;
    }

    static bool IsClothes(string part) { int c = int.Parse(part.Split('|')[0], IC); return c >= 240 && c <= 247; }

    /// <summary>A sample built at the origin under a pivot (clothes chains re-pointed to the body skeleton by bone name).</summary>
    sealed class Rig
    {
        public GameObject Pivot, Item, Skeleton;
        public List<DynamicBone> Dbs = new List<DynamicBone>();
    }

    static Rig Build(string part)
    {
        var prefab = Prefab(part, out string why);
        if (!prefab) throw new Exception(part + ": " + why);
        var r = new Rig { Pivot = Keep(new GameObject("cb_pivot")) };
        r.Item = Keep(Object.Instantiate(prefab));
        r.Item.transform.SetParent(r.Pivot.transform, false);
        r.Dbs = r.Item.GetComponentsInChildren<DynamicBone>(true).ToList();
        if (IsClothes(part))
        {
            if (!animPrefab) animPrefab = gd.LoadAsset<GameObject>("studio/base/00.unity3d", "p_cf_anim") ?? gd.LoadAsset<GameObject>("chara/oo_base.unity3d", "p_cf_anim");
            r.Skeleton = Keep(Object.Instantiate(animPrefab));
            var an = r.Skeleton.GetComponent<Animator>(); if (an) an.enabled = false;
            r.Skeleton.transform.SetParent(r.Pivot.transform, false);
            var body = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (var t in r.Skeleton.GetComponentsInChildren<Transform>(true)) if (!body.ContainsKey(t.name)) body[t.name] = t;
            foreach (var db in r.Dbs)
            {
                if (db.m_Root && body.TryGetValue(db.m_Root.name, out var rt)) db.m_Root = rt;
                if (db.m_Exclusions != null) db.m_Exclusions = db.m_Exclusions.Select(t => t && body.TryGetValue(t.name, out var b) ? b : t).ToList();
                if (db.m_notRolls != null) db.m_notRolls = db.m_notRolls.Select(t => t && body.TryGetValue(t.name, out var b) ? b : t).ToList();
            }
        }
        return r;
    }

    // ------------------------------------------------------------ motions (Step 0's, about the origin)

    sealed class Motion
    {
        public string Kind; public float Amount = 1f;
        static float Ss(float u) { u = math.saturate(u); return u * u * (3f - 2f * u); }
        public void At(float t, out quaternion R, out float3 T)
        {
            R = quaternion.identity; T = float3.zero;
            switch (Kind)
            {
                case "shake": T = new float3(Amount * Ss((t - 0.5f) / 0.15f), 0, 0); break;
                case "turn": R = quaternion.RotateY(math.radians(60f * Ss((t - 0.5f) / 0.3f))); break;
                case "nod": R = quaternion.RotateX(math.radians(45f * Ss((t - 0.5f) / 0.3f))); break;
                case "jump": T = new float3(t >= 0.5f ? Amount : 0f, 0, 0); break;
                case "sway": T = new float3(t > 0.5f ? Amount * math.sin(2f * math.PI * (t - 0.5f)) : 0f, 0, 0); break;
            }
        }
        public float3 Apply(float t, float3 x) { At(t, out var R, out var T); return math.rotate(R, x) + T; }
    }

    static Motion M(string kind, float amount = 1f) => new Motion { Kind = kind, Amount = amount };

    // ------------------------------------------------------------ a chain set (one component, or every component of a part)

    /// <summary>The particles of DynamicBone chains at the build pose (pivot at the origin): positions, rotations, parents, values.</summary>
    sealed class ChainSet
    {
        public string Label;
        public int N;
        public List<int> Parent = new List<int>();
        public List<float3> Rest = new List<float3>();
        public List<quaternion> RestRot = new List<quaternion>();
        public List<ChainParams> Prm = new List<ChainParams>();
        public List<ChainRootValues> Roots = new List<ChainRootValues>();
        public List<float3> OwnerRest = new List<float3>();
        public List<int> ChainStart = new List<int>();
        public float Length;   // the largest path length from a root
        public List<int> Tips = new List<int>();
        public List<List<int>> Strands = new List<List<int>>();   // root-to-leaf paths without the root (the simulated particles)
        public List<DynamicBone> Dbs = new List<DynamicBone>();
        public List<string> RootNames = new List<string>();
        /// <summary>Per particle its transform's name ("#tip" for a tip).</summary>
        public List<string> Names = new List<string>();
        public int ZeroSegments;
    }

    static ChainSet SetOf(Rig rig, IList<DynamicBone> dbs, string label)
    {
        var cs = new ChainSet { Label = label };
        var stage = new DynamicBoneStage(new DynamicBoneOptions { FrameLocked = true });
        foreach (var db in dbs)
        {
            var c = stage.Add(db, DynamicBoneCategory.Other, colliderList: new List<MonoBehaviour>());
            if (c.ParticleCount < 2) continue;
            int off = cs.Parent.Count;
            cs.ChainStart.Add(off);
            cs.Dbs.Add(db);
            cs.RootNames.Add(c.Root ? c.Root.name : "-");
            for (int i = 0; i < c.ParticleCount; i++)
            {
                int p = c.Parent(i);
                cs.Parent.Add(p < 0 ? -1 : p + off);
                cs.Rest.Add(c.Position(i));
                var t = c.ParticleTransform(i);
                cs.Names.Add(t ? t.name : "#tip");
                var pt = p >= 0 ? c.ParticleTransform(p) : null;
                cs.RestRot.Add(t ? (quaternion)t.rotation : pt ? (quaternion)pt.rotation : quaternion.identity);
                var pp = ChainParams.Of(c.Damping(i), c.Elasticity(i), c.Stiffness(i), c.Inert(i), c.Radius(i));
                pp.Weight = c.Weight;
                cs.Prm.Add(pp);
                cs.Length = math.max(cs.Length, c.BoneLength(i));
                if (p >= 0 && math.distance(c.Position(i), c.Position(p)) < 1e-4f) cs.ZeroSegments++;
            }
            var root = c.Root;
            cs.Roots.Add(ChainRootValues.Of(db.m_Gravity, db.m_Force, root ? (float3)root.InverseTransformDirection(db.m_Gravity) : (float3)db.m_Gravity, c.ObjScale));
            cs.OwnerRest.Add(c.Owner ? (float3)c.Owner.position : cs.Rest[off]);
        }
        cs.N = cs.Parent.Count;
        var kids = new List<int>[cs.N];
        for (int i = 0; i < cs.N; i++) kids[i] = new List<int>();
        for (int i = 0; i < cs.N; i++) if (cs.Parent[i] >= 0) kids[cs.Parent[i]].Add(i);
        for (int i = 0; i < cs.N; i++)
        {
            if (cs.Parent[i] < 0 || kids[i].Count > 0) continue;
            cs.Tips.Add(i);
            var path = new List<int> { i };
            while (cs.Parent[path[path.Count - 1]] >= 0) path.Add(cs.Parent[path[path.Count - 1]]);
            path.Reverse();
            cs.Strands.Add(path.Skip(1).ToList());
        }
        return cs;
    }

    // ------------------------------------------------------------ runners: one trajectory a 60-Hz tick

    /// <summary>The HS2-compatible chain (frame-locked, one step a tick) on a fresh rig of the sample; optional colliders.</summary>
    /// <summary>The reference options: frame-locked 60-Hz steps, the bones reset every step, unless
    /// <paramref name="faithful"/> (the product's faithful AnimatePhysics: no reset on a frame without a 50-Hz fixed tick, 2.9.6).</summary>
    static DynamicBoneOptions RefOptions(bool faithful) => new DynamicBoneOptions { FrameLocked = true, FaithfulAnimatePhysics = faithful };

    static List<float3[]> RunHs2(string part, IList<int> componentIndex, Motion mot, float seconds, Func<float, (float3 a, float3 b, float r)> capsule = null, bool faithful = false)
    {
        var rig = Build(part);
        var dbs = componentIndex == null ? rig.Dbs : componentIndex.Select(i => rig.Dbs[i]).ToList();
        DynamicBoneCollider col = null;
        GameObject colGo = null;
        if (capsule != null)
        {
            colGo = Keep(new GameObject("cb_capsule"));
            col = colGo.AddComponent<DynamicBoneCollider>();
            var c0 = capsule(0f);
            col.m_Direction = 0; col.m_Center = Vector3.zero; col.m_Radius = c0.r; col.m_Height = 2f * (math.distance(c0.a, c0.b) * 0.5f + c0.r); col.m_Bound = 0;
        }
        var stage = new DynamicBoneStage(RefOptions(faithful));
        var chains = new List<DynamicBoneChain>();
        foreach (var db in dbs)
        {
            var c = stage.Add(db, DynamicBoneCategory.Other, colliderList: col ? new List<MonoBehaviour> { col } : new List<MonoBehaviour>());
            if (c.ParticleCount >= 2) chains.Add(c);
        }
        stage.ApplySwitches();
        var traj = new List<float3[]>();
        int ticks = (int)math.round(seconds / DT);
        for (int k = 1; k <= ticks; k++)
        {
            float t = k * DT;
            mot.At(t, out var R, out var T);
            rig.Pivot.transform.SetPositionAndRotation(T, R);
            if (capsule != null) { var c = capsule(t); colGo.transform.SetPositionAndRotation((Vector3)(0.5f * (c.a + c.b)), Quaternion.FromToRotation(Vector3.right, (Vector3)math.normalizesafe(c.b - c.a, new float3(1, 0, 0)))); }
            stage.Step(new MotionFrame(DT, DT, t, k));
            var x = new List<float3>();
            foreach (var c in chains) for (int i = 0; i < c.ParticleCount; i++) x.Add(c.Position(i));
            traj.Add(x.ToArray());
        }
        foreach (var g in new[] { rig.Pivot, rig.Item, rig.Skeleton, colGo }) if (g) { trash.Remove(g); Object.DestroyImmediate(g); }
        return traj;
    }

    /// <summary>The product chain: frames of <paramref name="frameDt"/> on the substep clock (h = 1/(60 n), at most 4n a frame), the anchors
    /// of the frame's end; the recorded positions are the frame's output (XOut, what the port reads). <paramref name="prepare"/> may change the state, settings, collision or wind before the run.</summary>
    static List<float3[]> RunB(ChainSet cs, Motion mot, float seconds, ChainSettings prm, float frameDt = DT, Action<ChainState, ChainCollision> prepare = null,
                               Action<float, ChainCollision> perFrame = null, ClothWind wind = null, IList<int2> pairs = null, bool perSubstep = false)
    {
        using var s = new ChainState(cs.Parent);
        using var col = new ChainCollision();
        for (int i = 0; i < cs.N; i++) s.Params[i] = cs.Prm[i];
        for (int c = 0; c < cs.Roots.Count; c++) s.Roots[c] = cs.Roots[c];
        s.ValuesChanged();
        void Pose(float t)
        {
            mot.At(t, out var R, out var T);
            for (int i = 0; i < cs.N; i++) { s.A[i] = math.rotate(R, cs.Rest[i]) + T; s.Rot[i] = math.mul(R, cs.RestRot[i]); }
            for (int c = 0; c < cs.Roots.Count; c++) s.Owner[c] = math.rotate(R, cs.OwnerRest[c]) + T;
        }
        Pose(0f);
        if (pairs != null) s.SetPairs(pairs);
        s.Reset();
        prepare?.Invoke(s, col);
        prm.CollideBody = false; prm.CollideClothes = false;
        var traj = new List<float3[]>();
        runStepMs = 0; runSubsteps = 0;
        int n = math.max(1, prm.Substeps);
        double h = (double)prm.StepDt / n;
        double acc = 0, clock = 0, time = 0;
        int nextTick = 1;
        int frames = (int)math.round(seconds / frameDt);
        for (int f = 0; f < frames; f++)
        {
            time += frameDt;
            acc += frameDt;
            int k = (int)math.floor(acc / h + 1e-9);
            k = math.min(k, 4 * n);
            acc -= k * h;
            if (acc < 0) acc = 0;
            perFrame?.Invoke((float)time, col);
            if (perSubstep)
            {
                for (int q = 0; q < k; q++) { clock += h; Pose((float)clock); long t0 = Stopwatch.GetTimestamp(); ChainSolver.Step(s, prm, col, wind, 1, (float)clock); StepTime(t0, 1); RecordTicks(); }
            }
            else
            {
                clock += k * h;
                Pose((float)time);
                long t0 = Stopwatch.GetTimestamp();
                if (k > 0) ChainSolver.Step(s, prm, col, wind, k, (float)clock);
                StepTime(t0, k);
                RecordTicks();
            }
        }
        return traj;

        void StepTime(long t0, int k)
        {
            runStepMs += (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            runSubsteps += k;
        }

        // what the bone port reads: the frame's output (XOut; the simulated X plus the output pass, ChainLengthPass.Output)
        void RecordTicks()
        {
            while (nextTick * (double)DT <= clock + 1e-9) { traj.Add(s.XOut.ToArray()); nextTick++; }
        }
    }

    /// <summary>7.1's minimal chain (A): the graph of BuildChain, max distance 0.2 a segment of depth, the cloth step (8 substeps a frame).</summary>
    static List<float3[]> RunA(ChainSet cs, Motion mot, float seconds)
    {
        var parent = new NativeArray<int>(cs.Parent.ToArray(), Allocator.TempJob);
        var pos = new NativeArray<float3>(cs.Rest.ToArray(), Allocator.TempJob);
        ClothSim sim;
        try { sim = new ClothSim(ClothGraph.BuildChain(parent, pos)); }
        finally { parent.Dispose(); pos.Dispose(); }
        using var c = new ClothCollision();
        var traj = new List<float3[]>();
        try
        {
            sim.State.SetChainReach(sim.Graph, 0.2f);
            var prm = ClothParams.Defaults;
            prm.Substeps = 8; prm.StepDt = DT; prm.ChainBendCompliance = 1e-3f; prm.ContactOffset = 0.01f; prm.Thickness = 0.02f; prm.SelfCollision = false;
            var a = new NativeArray<float3>(cs.N, Allocator.TempJob);
            try
            {
                int ticks = (int)math.round(seconds / DT);
                for (int k = 0; k <= ticks; k++)
                {
                    float t = k * DT;
                    for (int i = 0; i < cs.N; i++) a[i] = mot.Apply(t, cs.Rest[i]);
                    sim.State.MoveAnchors(a, prm.WakeMove);
                    ClothSolver.AnchorsOut(sim.State, c, prm);
                    ClothSolver.ContactTargets(sim.State, c, prm);
                    if (k == 0) { sim.State.ResetToAnchors(); continue; }
                    sim.Step(c, prm);
                    traj.Add(sim.State.X.ToArray());
                }
            }
            finally { a.Dispose(); }
        }
        finally { sim.Dispose(); }
        return traj;
    }

    // ------------------------------------------------------------ Step 0's metrics (bench.py)

    struct Shake { public float Peak, Over, Settle; }

    static Shake ShakeMetrics(ChainSet cs, List<float3[]> traj, Motion mot, float stop, int axis = 0)
    {
        var tips = cs.Tips.Count > 0 ? cs.Tips : new List<int> { cs.N - 1 };
        float L = math.max(cs.Length, 1e-3f);
        float tol = math.max(0.02f * L, 0.01f);
        var r = new Shake();
        for (int k = 0; k < traj.Count; k++)
        {
            float t = (k + 1) * DT;
            foreach (int i in tips)
            {
                float3 dev = traj[k][i] - mot.Apply(t, cs.Rest[i]);
                float m = math.length(dev);
                r.Peak = math.max(r.Peak, m);
                if (t > stop)
                {
                    r.Over = math.max(r.Over, dev[axis]);
                    if (m > tol) r.Settle = t - stop;
                }
            }
        }
        return r;
    }

    static float StillError(ChainSet cs, float3[] a, float3[] b)
    {
        float e = 0f;
        for (int i = 0; i < cs.N; i++) if (cs.Parent[i] >= 0) e = math.max(e, math.distance(a[i], b[i]));
        return e;
    }

    /// <summary>the tolerance, stated before Step 0's run: still within max(0.02, 2 % L); the shake's overshoot within max(0.05, 30 % of HS2's)
    /// of HS2's; the settle within [0.67, 1.5] x HS2's (or both under 0.1 s, or within 0.05 s).</summary>
    static (bool still, bool over, bool settle) Within(float length, float still, Shake c, Shake h)
    {
        float L = math.max(length, 1e-3f);
        bool s = still <= math.max(0.02f, 0.02f * L);
        bool o = math.abs(c.Over - h.Over) <= math.max(0.05f, 0.3f * math.abs(h.Over));
        bool t = (c.Settle <= 0.1f && h.Settle <= 0.1f) || (h.Settle > 0f && c.Settle / h.Settle >= 0.67f && c.Settle / h.Settle <= 1.5f) || math.abs(c.Settle - h.Settle) <= 0.05f;
        return (s, o, t);
    }

    // ------------------------------------------------------------ CSV for the plots

    static void Csv(string name, IEnumerable<string> lines)
    {
        Directory.CreateDirectory(BenchDir);
        File.WriteAllLines(Path.Combine(BenchDir, name), lines, new UTF8Encoding(false));
    }

    static string P(float3 v) => $"{F(v.x, 5)},{F(v.y, 5)},{F(v.z, 5)}";
}
