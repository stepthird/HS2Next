// ChainKernelTest (Phase 7.4; package K): the chain kernel (HS2Next.Cloth: ChainSolver, SkinnedField,
// GarmentSurface, ClothWind, BodyField's weights) by numbers, headless.
//   ChainKernelTest.Run        edit mode, no graphics device; synthetic chains, fields and garments only (no character): IM1, IM3, IM4, IM8,
//                              IL3, IL6, IC3, IW1, IW2, IR1 and the kernel's own checks; report Spike/out/chain/chain_kernel_report.txt
//   ChainKernelTest.RunField   edit mode, headless; the clothed targets of Tools/targets.json and the chain-rich variant (BR-Chan with the
//                              pleated skirt illusion.hs2#4 and the back hair "Straight2") in plain animations: the skinned field against the
//                              posed field (IC1), the per-node query against the nearest-vertex form (IC2), the bake time and memory (IT6, IT8),
//                              the Burst query (IT7) and the garments' skinning and hash (IT5); report Spike/out/chain/chain_field_report.txt
// Nothing is viewed: every result is a number. The checks live in partial files of this class: a static method Headless_<part>() is a part
// of Run, Field_<part>() a part of RunField (ordinal order of the names); -only IM1+IC3 runs those groups; -report <path> keeps a run apart.
// The header prints BurstCompiler.IsEnabled and the kernel's probe job's managed flag (0 = Burst code ran) with its control (1 = managed).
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

public static partial class ChainKernelTest
{
    public static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "chain");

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

    static readonly System.Globalization.CultureInfo IC = System.Globalization.CultureInfo.InvariantCulture;
    static string G(double v) => v.ToString("G6", IC);
    static string F(double v, int d = 3) => v.ToString("F" + d, IC);
    static string V(float3 v, int d = 4) => $"({F(v.x, d)}, {F(v.y, d)}, {F(v.z, d)})";

    static List<MethodInfo> Parts(string prefix) =>
        typeof(ChainKernelTest).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(m => m.Name.StartsWith(prefix, StringComparison.Ordinal) && m.GetParameters().Length == 0 && m.ReturnType == typeof(void))
            .OrderBy(m => m.Name, StringComparer.Ordinal).ToList();

    /// <summary>The synthetic checks (in -Quick).</summary>
    public static void Run() => RunParts("Headless_", "chain_kernel_report.txt", "ChainKernelTest.Run (headless)", "CHAIN KERNEL TEST DONE");

    /// <summary>The checks on the targets (IC1, IC2, IT5-IT8 first reads).</summary>
    public static void RunField() => RunParts("Field_", "chain_field_report.txt", "ChainKernelTest.RunField (headless)", "CHAIN FIELD TEST DONE");

    static void RunParts(string prefix, string reportName, string title, string done)
    {
        rep = new StringBuilder(); passes = fails = warns = 0; perGroup.Clear(); measurements.Clear();
        var o = Arg("-only");
        only = TestOnly.Of(o == null ? null : o.Split(',', '+').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
        Directory.CreateDirectory(OutDir);
        string report = Arg("-report") ?? Path.Combine(OutDir, reportName);
        var sw = Stopwatch.StartNew();
        int workers = JobsUtility.JobWorkerCount;
        try
        {
            rep.AppendLine($"{title} (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}, cpu {SystemInfo.processorType}, {SystemInfo.processorCount} threads, job workers {workers})");
            rep.AppendLine($"   BurstCompiler.IsEnabled {BurstCompiler.IsEnabled}; kernel probe job managed flag {ClothBurst.ProbeManaged()} (0 = Burst code); control job without the attribute {ClothBurst.ProbeManagedControl()} (1 = managed)");
            current = "burst";
            Check("the kernel's jobs run as Burst code (probe flag 0, control 1)", BurstCompiler.IsEnabled && ClothBurst.ProbeManaged() == 0 && ClothBurst.ProbeManagedControl() == 1);
            var parts = Parts(prefix);
            Info("parts: " + string.Join(", ", parts.Select(p => p.Name.Substring(prefix.Length))));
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
            try { CloseHosts(); } catch (Exception e) { Info("host close threw: " + e.Message); }
        }
        if (only?.Unknown.Count > 0) { current = "-only"; Check(TestOnly.CheckName, false, only.UnknownText); }
        var sum = new StringBuilder();
        sum.AppendLine($"SUMMARY: {passes} PASS, {fails} FAIL ({warns} WARN, {sw.Elapsed.TotalSeconds:F0} s)");
        foreach (var kv in perGroup.OrderBy(k => k.Key, StringComparer.Ordinal)) sum.AppendLine($"  {kv.Key}: {kv.Value.pass} pass, {kv.Value.fail} fail");
        if (measurements.Count > 0) { sum.AppendLine("measurements:"); foreach (var m in measurements) sum.AppendLine("  " + m); }
        sum.AppendLine(title);
        rep.Insert(0, sum.ToString());
        File.WriteAllText(report, rep.ToString(), new UTF8Encoding(false));
        Debug.Log($"{done}: {passes} PASS, {fails} FAIL");
        if (fails > 0) TestExit.Exit(1);
    }

    static partial void CloseHosts();

    // ------------------------------------------------------------ helpers

    static string Sha(NativeArray<float3> a)
    {
        var bytes = new byte[a.Length * 12];
        for (int i = 0; i < a.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(a[i].x), 0, bytes, i * 12, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(a[i].y), 0, bytes, i * 12 + 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(a[i].z), 0, bytes, i * 12 + 8, 4);
        }
        using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", "").Substring(0, 16).ToLowerInvariant();
    }

    static float Q(List<float> sorted, double q) => sorted.Count == 0 ? float.NaN : sorted[Math.Min(sorted.Count - 1, (int)(q * (sorted.Count - 1) + 0.5))];
    static double Med(List<double> l) { if (l.Count == 0) return double.NaN; var s = l.OrderBy(x => x).ToList(); return s[s.Count / 2]; }

    /// <summary>The machine's CPU load over half a second (printed beside every time).</summary>
    static string Load()
    {
        try
        {
            using var p = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            p.NextValue(); System.Threading.Thread.Sleep(500);
            return $"cpu {p.NextValue():F0} %";
        }
        catch (Exception e) { return "load unknown (" + e.GetType().Name + ")"; }
    }
}
