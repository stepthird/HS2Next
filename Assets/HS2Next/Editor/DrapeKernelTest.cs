// DrapeKernelTest (Phase 7.2): the drape tools' kernel additions (assembly HS2Next.Cloth) by
// numbers, headless. DrapeKernelTest.Run: edit mode, no graphics device needed; report Spike/out/drape/drape_kernel_report.txt.
// DM2-DM14 run on synthetic fixtures (sheets, strips, tubes, box fields, UV triangles); DM1 (with DK4's kernel side) runs
// 7.1's EK1 settle of BR-Chan's top (Idle_00, the body field at 0.05, 600 steps) and compares its drape with the SHA-256
// recorded on the tree before the first 7.2 kernel change; the same part measures the new jobs on the target's meshes.
// The checks live in partial files of this class: a static method Headless_<part>() is a part of Run (ordinal order of the
// names); -only DM1+DM5 runs those groups. The header prints BurstCompiler.IsEnabled and the kernel's probe job's managed
// flag (0 = Burst code ran) with a control job without the compile attribute (1 = managed). Nothing is viewed: every result
// is a number.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HS2Next.ClothKernel;
using HS2Next.Content;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static partial class DrapeKernelTest
{
    public static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "drape");
    static string Report => Arg("-report") ?? Path.Combine(OutDir, "drape_kernel_report.txt");

    static StringBuilder rep;
    static int passes, fails, warns;
    static string current = "";
    static readonly Dictionary<string, (int pass, int fail)> perGroup = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
    static readonly List<string> measurements = new List<string>();
    static TestOnly only;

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

    /// <summary>Runs one group (skipped unless -only names it); an exception is a FAIL of the group.</summary>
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

    static string G(double v) => v.ToString("G6", System.Globalization.CultureInfo.InvariantCulture);
    static string F(double v, int d = 3) => v.ToString("F" + d, System.Globalization.CultureInfo.InvariantCulture);
    static string E(double v) => v.ToString("E2", System.Globalization.CultureInfo.InvariantCulture);

    static List<MethodInfo> Parts(string prefix) =>
        typeof(DrapeKernelTest).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(m => m.Name.StartsWith(prefix, StringComparison.Ordinal) && m.GetParameters().Length == 0 && m.ReturnType == typeof(void))
            .OrderBy(m => m.Name, StringComparer.Ordinal).ToList();

    public static void Run()
    {
        rep = new StringBuilder(); passes = fails = warns = 0; perGroup.Clear(); measurements.Clear();
        var o = Arg("-only");
        only = TestOnly.Of(o == null ? null : o.Split(',', '+').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
        Directory.CreateDirectory(OutDir);
        var sw = Stopwatch.StartNew();
        int workers = JobsUtility.JobWorkerCount;
        try
        {
            rep.AppendLine($"DrapeKernelTest (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}, cpu {SystemInfo.processorType}, {SystemInfo.processorCount} threads, job workers {workers})");
            rep.AppendLine($"   BurstCompiler.IsEnabled {BurstCompiler.IsEnabled}; kernel probe job managed flag {ClothBurst.ProbeManaged()} (0 = Burst code); control job without the attribute {ClothBurst.ProbeManagedControl()} (1 = managed)");
            current = "burst";
            Check("the kernel's jobs run as Burst code (probe flag 0, control 1)", BurstCompiler.IsEnabled && ClothBurst.ProbeManaged() == 0 && ClothBurst.ProbeManagedControl() == 1);
            var parts = Parts("Headless_");
            Info("parts: " + string.Join(", ", parts.Select(p => p.Name.Substring("Headless_".Length))));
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
            JobsUtility.JobWorkerCount = workers;
            try { Env.Close(); } catch (Exception e) { Info("environment close threw: " + e.Message); }
        }
        if (only?.Unknown.Count > 0) { current = "-only"; Check(TestOnly.CheckName, false, only.UnknownText); }
        var sum = new StringBuilder();
        sum.AppendLine($"SUMMARY: {passes} PASS, {fails} FAIL ({warns} WARN, {sw.Elapsed.TotalSeconds:F0} s)");
        foreach (var kv in perGroup.OrderBy(k => k.Key, StringComparer.Ordinal)) sum.AppendLine($"  {kv.Key}: {kv.Value.pass} pass, {kv.Value.fail} fail");
        if (measurements.Count > 0) { sum.AppendLine("measurements:"); foreach (var m in measurements) sum.AppendLine("  " + m); }
        sum.AppendLine("DrapeKernelTest.Run (headless)");
        rep.Insert(0, sum.ToString());
        File.WriteAllText(Report, rep.ToString(), new UTF8Encoding(false));
        Debug.Log($"DRAPE KERNEL TEST DONE: {passes} PASS, {fails} FAIL");
        if (fails > 0) TestExit.Exit(1);
    }

    // ------------------------------------------------------------ hashing

    static string Sha(NativeArray<float3> a)
    {
        var bytes = new byte[a.Length * 12];
        for (int i = 0; i < a.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(a[i].x), 0, bytes, i * 12, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(a[i].y), 0, bytes, i * 12 + 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(a[i].z), 0, bytes, i * 12 + 8, 4);
        }
        using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

    static bool BitEqual(float3 a, float3 b) => math.all(math.asint(a) == math.asint(b));

    static double3 D(float3 f) => new double3(f.x, f.y, f.z);

    // ------------------------------------------------------------ synthetic meshes

    /// <summary>A mesh's arrays for the kernel with one identity bone (positions are world positions).</summary>
    sealed class Synth : IDisposable
    {
        public ClothMeshData Mesh;
        public void Dispose()
        {
            if (Mesh.Vertices.IsCreated) Mesh.Vertices.Dispose();
            if (Mesh.Indices.IsCreated) Mesh.Indices.Dispose();
            if (Mesh.BoneIndex.IsCreated) Mesh.BoneIndex.Dispose();
            if (Mesh.BoneWeight.IsCreated) Mesh.BoneWeight.Dispose();
            if (Mesh.SkinMatrices.IsCreated) Mesh.SkinMatrices.Dispose();
        }
    }

    static Synth MakeSynth(IList<float3> v, IList<int> idx)
    {
        var s = new Synth();
        s.Mesh.Vertices = new NativeArray<float3>(v.ToArray(), Allocator.Persistent);
        s.Mesh.Indices = new NativeArray<int>(idx.ToArray(), Allocator.Persistent);
        s.Mesh.BoneIndex = new NativeArray<int4>(v.Count, Allocator.Persistent);
        var w = new float4[v.Count];
        for (int i = 0; i < w.Length; i++) w[i] = new float4(1f, 0f, 0f, 0f);
        s.Mesh.BoneWeight = new NativeArray<float4>(w, Allocator.Persistent);
        s.Mesh.SkinMatrices = new NativeArray<float4x4>(new[] { float4x4.identity }, Allocator.Persistent);
        return s;
    }

    /// <summary>A graph of a synthetic mesh (identity skin).</summary>
    static ClothGraph BuildGraph(IList<float3> v, IList<int> idx, ClothBuildOptions o)
    {
        using (var s = MakeSynth(v, idx)) return ClothGraph.Build(s.Mesh, o);
    }

    /// <summary>A sim of a synthetic mesh: every particle free with max distance <paramref name="maxDistance"/>, anchors at the rest.</summary>
    static ClothSim SimOf(IList<float3> v, IList<int> idx, float maxDistance, ClothBuildOptions? o = null)
    {
        var sim = new ClothSim(BuildGraph(v, idx, o ?? ClothBuildOptions.Defaults));
        sim.State.SetMaxDistance(maxDistance);
        AnchorsHere(sim);
        return sim;
    }

    /// <summary>A grid sheet of nx x nz vertices, spacing d, in the plane through origin spanned by axes u and w.</summary>
    static (List<float3> v, List<int> idx) Sheet(int nx, int nz, float d, float3 origin, float3 u, float3 w)
    {
        var v = new List<float3>();
        var idx = new List<int>();
        for (int k = 0; k < nz; k++)
            for (int i = 0; i < nx; i++) v.Add(origin + u * (i * d) + w * (k * d));
        for (int k = 0; k + 1 < nz; k++)
            for (int i = 0; i + 1 < nx; i++)
            {
                int a = k * nx + i, b = a + 1, c = a + nx, e = c + 1;
                if (((i + k) & 1) == 0) { idx.AddRange(new[] { a, c, b, b, c, e }); }
                else { idx.AddRange(new[] { a, c, e, a, e, b }); }
            }
        return (v, idx);
    }

    /// <summary>A closed box mesh (outward faces by (b - a) x (c - a)), centred at c, half size h.</summary>
    static (List<float3> v, List<int> idx) BoxMesh(float3 c, float3 h, int div = 8)
    {
        var v = new List<float3>();
        var idx = new List<int>();
        void Face(float3 n, float3 u, float3 w)
        {
            int start = v.Count;
            for (int j = 0; j <= div; j++)
                for (int i = 0; i <= div; i++)
                {
                    float su = -1f + 2f * i / div, sw = -1f + 2f * j / div;
                    float3 p = n + u * su + w * sw;
                    v.Add(c + p * h);
                }
            for (int j = 0; j < div; j++)
                for (int i = 0; i < div; i++)
                {
                    int a = start + j * (div + 1) + i, b = a + 1, d0 = a + div + 1, e = d0 + 1;
                    idx.AddRange(new[] { a, b, e, a, e, d0 });
                }
        }
        // u x w = n for each face so (b - a) x (c - a) points along n
        Face(new float3(1, 0, 0), new float3(0, 1, 0), new float3(0, 0, 1));
        Face(new float3(-1, 0, 0), new float3(0, 0, 1), new float3(0, 1, 0));
        Face(new float3(0, 1, 0), new float3(0, 0, 1), new float3(1, 0, 0));
        Face(new float3(0, -1, 0), new float3(1, 0, 0), new float3(0, 0, 1));
        Face(new float3(0, 0, 1), new float3(1, 0, 0), new float3(0, 1, 0));
        Face(new float3(0, 0, -1), new float3(0, 1, 0), new float3(1, 0, 0));
        return (v, idx);
    }

    /// <summary>A field of a synthetic mesh (no skinning).</summary>
    static BodyField FieldOf((List<float3> v, List<int> idx) m, float voxel)
    {
        var verts = new NativeArray<float3>(m.v.ToArray(), Allocator.TempJob);
        var ind = new NativeArray<int>(m.idx.ToArray(), Allocator.TempJob);
        try { return BodyField.Bake(new[] { new BodyFieldPart { Vertices = verts, Indices = ind } }, voxel); }
        finally { verts.Dispose(); ind.Dispose(); }
    }

    static float FieldAt(BodyField f, float3 p) => f.Sample(p, out float d, out _) ? d : float.NaN;

    /// <summary>Puts a sim's particles at their current positions as anchors (and anchors out) and resets the run.</summary>
    static void AnchorsHere(ClothSim s)
    {
        NativeArray<float3>.Copy(s.State.X, s.State.Anchor);
        NativeArray<float3>.Copy(s.State.X, s.State.AnchorOut);
        for (int i = 0; i < s.State.Count; i++) { s.State.P[i] = s.State.X[i]; s.State.X0[i] = s.State.X[i]; s.State.V[i] = float3.zero; }
    }

    /// <summary>The edit solve's values from the defaults (self-collision off): compression 0.9, the max distance lifted or kept.</summary>
    static ClothParams EditParams(bool lifted) => ClothEditSolve.Params(ClothParams.Defaults, ClothEditSolve.DefaultCompression, lifted);

    /// <summary>The edit targets of a sim from its positions now as the source (nothing moved, nothing shrunk).</summary>
    static void TargetsHere(ClothSim s)
    {
        using (var src = new NativeArray<float3>(s.State.X, Allocator.TempJob))
            ClothEditSolve.Targets(s.Graph, s.State, src, ClothEditSolve.DefaultShrink, true, ClothEditSolve.DefaultShrinkMoved);
    }
}
