// Finding keys at scale (7.4a): FindingList merges a repeat of (code, path) through a dictionary keyed by code, a separator
// and path. Unity's Mono stops a string's hash at a NUL character, so with a NUL separator every key of one code had one
// hash and n findings of one code (one per node of a scene load) took n^2 time in the Editor and the player; plain Mono
// hashes the whole string. Here: keys of one code with the separator in use hash to as many values as there are keys;
// 8,000 findings of one code are added in at most three times the time of 8,000 findings of 8,000 codes on the same paths
// (the control: a difference before the separator hashes apart in every runtime; median of three each); merging still
// counts repeats.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace HS2Next.Save.Tests
{
    public static class InfraTests_FindingKeys
    {
        const int N = 8000;

        static string PathOf(int i) => "ext:org.findingkeys@nodes/" + i.ToString("x32") + "/";

        static double AddMs(bool oneCode)
        {
            var times = new List<double>();
            for (int k = 0; k < 3; k++)
            {
                var l = new FindingList();
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < N; i++) l.Info(oneCode ? "ext.unknown" : "ext.unknown" + i, PathOf(i), "ext block kept unchanged (no handler)");
                times.Add(sw.Elapsed.TotalMilliseconds);
                if (l.Count != N) times[times.Count - 1] = double.NaN;
            }
            times.Sort();
            return times[1];
        }

        public static void Run(TestRunner t)
        {
            // the runtime's string hash over keys of one code: the separator FindingList uses, and NUL (information)
            int sep = Enumerable.Range(0, N).Select(i => StringComparer.Ordinal.GetHashCode("ext.unknown\u0001" + PathOf(i))).Distinct().Count();
            int nul = Enumerable.Range(0, N).Select(i => StringComparer.Ordinal.GetHashCode("ext.unknown\u0000" + PathOf(i))).Distinct().Count();
            t.Info($"finding keys: {N} keys of one code hash to {sep} values with U+0001 between code and path, to {nul} with NUL (this runtime)");
            t.Equal(N, sep, "finding keys: keys of one code with U+0001 between code and path hash to as many values as keys");

            AddMs(false);   // warm-up
            double distinct = AddMs(false), one = AddMs(true), ratio = one / distinct;
            t.Info($"finding keys: {N} findings of {N} codes added in {distinct:F2} ms, of one code in {one:F2} ms; ratio {ratio:F2} (bar 3)");
            t.Check(ratio <= 3, "finding keys: findings of one code are added in at most three times the time of findings of as many codes (" + ratio.ToString("F2") + ")");

            // merging is unchanged: a repeat of (code, path) counts on the first finding, a new path is a new finding
            var m = new FindingList();
            for (int i = 0; i < N; i++) m.Info("ext.unknown", PathOf(i), "first");
            m.Warning("ext.unknown", PathOf(17), "again");
            m.Info("ext.other", PathOf(17), "another code");
            t.Check(m.Count == N + 1 && m[17].Count == 2 && m[17].Severity == FindingSeverity.Warning && m[17].Message == "first" && m[N].Code == "ext.other",
                "finding keys: a repeat of (code, path) counts on the first finding and keeps its text; another code on the same path is a new finding");
        }
    }
}
