// UndressKernelTest (Phase 7.3): the kernel's additions for undressing, tearing and
// grabbing (assembly HS2Next.Cloth) by numbers, headless. UndressKernelTest.Run: edit mode, no graphics device needed; report
// Spike/out/undress/undress_kernel_report.txt. OM1-OM4, OM7, OM11 run on synthetic fixtures (tubes, rings, fans, strips,
// sheets); OM9 runs 7.1's EK1 settle of BR-Chan's top (Idle_00, the body field at 0.05, 600 steps) and compares its drape with
// the SHA-256 recorded on the tree before the first 7.3 kernel change, and a drag of it with the report off and armed; OR5 runs
// the report and the split choice for worker counts 0, 1 and the default and both layouts; OMX reports the boundary loops of
// the targets' garments. The checks live in partial files of this class: a static method Headless_<part>() is a part of Run
// (ordinal order of the names); -only OM1+OM9 runs those groups. The header prints BurstCompiler.IsEnabled and the kernel's
// probe job's managed flag (0 = Burst code ran) with a control job without the compile attribute (1 = managed). Nothing is
// viewed: every result is a number.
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

public static partial class UndressKernelTest
{
    public static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "undress");
    static string Report => Arg("-report") ?? Path.Combine(OutDir, "undress_kernel_report.txt");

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

    static List<MethodInfo> Parts(string prefix) =>
        typeof(UndressKernelTest).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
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
            rep.AppendLine($"UndressKernelTest (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}, cpu {SystemInfo.processorType}, {SystemInfo.processorCount} threads, job workers {workers})");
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
        sum.AppendLine("UndressKernelTest.Run (headless)");
        rep.Insert(0, sum.ToString());
        File.WriteAllText(Report, rep.ToString(), new UTF8Encoding(false));
        Debug.Log($"UNDRESS KERNEL TEST DONE: {passes} PASS, {fails} FAIL");
        if (fails > 0) TestExit.Exit(1);
    }

    // ------------------------------------------------------------ hashing

    static string Sha(NativeArray<float3> a) => Sha(a, 0, a.Length);

    static string Sha(NativeArray<float3> a, int from, int count)
    {
        var bytes = new byte[count * 12];
        for (int i = 0; i < count; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(a[from + i].x), 0, bytes, i * 12, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(a[from + i].y), 0, bytes, i * 12 + 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(a[from + i].z), 0, bytes, i * 12 + 8, 4);
        }
        return ShaOf(bytes);
    }

    static string ShaOf(byte[] bytes)
    {
        using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

    /// <summary>A running digest of integers and floats (bits), for sequences of reports and split choices.</summary>
    sealed class Digest
    {
        readonly MemoryStream ms = new MemoryStream();
        public void Add(int v) { var b = BitConverter.GetBytes(v); ms.Write(b, 0, 4); }
        public void Add(float v) { var b = BitConverter.GetBytes(v); ms.Write(b, 0, 4); }
        public void Add(float3 v) { Add(v.x); Add(v.y); Add(v.z); }
        public string Hex => ShaOf(ms.ToArray());
    }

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
    static ClothGraph BuildGraph(IList<float3> v, IList<int> idx, ClothBuildOptions? o = null)
    {
        using (var s = MakeSynth(v, idx)) return ClothGraph.Build(s.Mesh, o ?? ClothBuildOptions.Defaults);
    }

    /// <summary>A sim of a synthetic mesh: every particle free with max distance <paramref name="maxDistance"/>, anchors at the rest.</summary>
    static ClothSim SimOf(IList<float3> v, IList<int> idx, float maxDistance, ClothBuildOptions? o = null)
    {
        var sim = new ClothSim(BuildGraph(v, idx, o));
        sim.State.SetMaxDistance(maxDistance);
        AnchorsHere(sim);
        return sim;
    }

    /// <summary>Puts a sim's particles at their current positions as anchors (and anchors out) and resets the run.</summary>
    static void AnchorsHere(ClothSim s)
    {
        NativeArray<float3>.Copy(s.State.X, s.State.Anchor);
        NativeArray<float3>.Copy(s.State.X, s.State.AnchorOut);
        for (int i = 0; i < s.State.Count; i++) { s.State.P[i] = s.State.X[i]; s.State.X0[i] = s.State.X[i]; s.State.V[i] = float3.zero; }
    }

    /// <summary>A grid sheet of nx x nz vertices, spacing d, in the plane through origin spanned by axes u and w (indices
    /// k * nx + i; every triangle wound as (b - a) x (c - a) along w x u).</summary>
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

    /// <summary>A tube around the y axis through <paramref name="centre"/>: <paramref name="rings"/> rings of <paramref name="segments"/>
    /// vertices (index ring * segments + segment), radius <paramref name="radius"/>, from y = centre.y up by <paramref name="height"/>,
    /// over <paramref name="arcDeg"/> degrees (360: closed around; less: an open sheet bent round). Quads for which
    /// <paramref name="skip"/>(segment, ring) is true are left out (a hole). Every triangle wound outward.</summary>
    static (List<float3> v, List<int> idx) Tube(int segments, int rings, float radius, float height, float3 centre, float arcDeg = 360f, Func<int, int, bool> skip = null)
    {
        bool closed = arcDeg >= 360f;
        var v = new List<float3>();
        var idx = new List<int>();
        int cols = segments;
        for (int k = 0; k < rings; k++)
            for (int i = 0; i < cols; i++)
            {
                double ang = closed ? 2.0 * Math.PI * i / segments : arcDeg * Math.PI / 180.0 * i / (segments - 1);
                v.Add(centre + new float3((float)(radius * Math.Cos(ang)), height * k / (rings - 1), (float)(radius * Math.Sin(ang))));
            }
        int quads = closed ? segments : segments - 1;
        for (int k = 0; k + 1 < rings; k++)
            for (int i = 0; i < quads; i++)
            {
                if (skip != null && skip(i, k)) continue;
                int i1 = (i + 1) % cols;
                int a = k * cols + i, b = k * cols + i1, c = (k + 1) * cols + i, d = (k + 1) * cols + i1;
                // outward for counter-clockwise angles seen from above: (a, c, b), (b, c, d)
                idx.AddRange(new[] { a, c, b, b, c, d });
            }
        return (v, idx);
    }

    /// <summary>A flat ring (annulus) in the xz plane through <paramref name="centre"/>: an inner and an outer circle of
    /// <paramref name="segments"/> vertices each.</summary>
    static (List<float3> v, List<int> idx) Annulus(int segments, float inner, float outer, float3 centre)
    {
        var v = new List<float3>();
        var idx = new List<int>();
        for (int k = 0; k < 2; k++)
            for (int i = 0; i < segments; i++)
            {
                double ang = 2.0 * Math.PI * i / segments;
                float r = k == 0 ? inner : outer;
                v.Add(centre + new float3((float)(r * Math.Cos(ang)), 0f, (float)(r * Math.Sin(ang))));
            }
        for (int i = 0; i < segments; i++)
        {
            int i1 = (i + 1) % segments;
            int a = i, b = i1, c = segments + i, d = segments + i1;
            idx.AddRange(new[] { a, b, c, b, d, c });
        }
        return (v, idx);
    }

    /// <summary>Two meshes as one (the second's indices shifted).</summary>
    static (List<float3> v, List<int> idx) Join((List<float3> v, List<int> idx) a, (List<float3> v, List<int> idx) b)
    {
        var v = new List<float3>(a.v); v.AddRange(b.v);
        var idx = new List<int>(a.idx); idx.AddRange(b.idx.Select(x => x + a.v.Count));
        return (v, idx);
    }

    static int Nearest(NativeArray<float3> x, float3 p)
    {
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < x.Length; i++) { float d = math.distancesq(x[i], p); if (d < bd) { bd = d; best = i; } }
        return best;
    }

    /// <summary>The edit solve of a drag (Rule P2b) from the defaults: gravity 0, quasi-static, max distance lifted, friction 0.</summary>
    static ClothParams DragParams()
    {
        var p = ClothEditSolve.Params(ClothParams.Defaults, ClothEditSolve.DefaultCompression, true);
        p.QuasiStatic = true;
        p.OverrideFriction = true;
        p.OverrideStaticFriction = 0f;
        p.OverrideKineticFriction = 0f;
        return p;
    }
}
