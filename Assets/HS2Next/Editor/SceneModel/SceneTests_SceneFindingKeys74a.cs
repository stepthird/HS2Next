// Scene finding keys at scale (7.4a): SceneFindings merges a repeat of (code, node) through a dictionary keyed by code, a
// separator and node id. Unity's Mono stops a string's hash at a NUL character, so with a NUL separator every key of one code
// had one hash and n findings of one code on n nodes took n^2 time in the Editor and the player; plain Mono hashes the whole
// string. Here: keys of one code with the separator in use hash to as many values as there are keys; 8,000 findings of one
// code on 8,000 nodes are added in at most three times the time of 8,000 findings of 8,000 codes on the same nodes (the
// control: a difference before the separator hashes apart in every runtime; median of three each); merging, Has and Remove
// still find (code, node).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2Next.Save;

namespace HS2Next.Scenes.Tests
{
    using HS2Next.Save.Tests;

    public static class SceneTests_SceneFindingKeys74a
    {
        const int N = 8000;

        static string Node(int i) => (0x5f000 + i).ToString("x32");

        static double AddMs(bool oneCode)
        {
            var times = new List<double>();
            for (int k = 0; k < 3; k++)
            {
                var l = new SceneFindings();
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < N; i++) l.Warning(oneCode ? "part.missingMod" : "part.missingMod" + i, Node(i), "a part's mod is not installed");
                times.Add(sw.Elapsed.TotalMilliseconds);
                if (l.Count != N) times[times.Count - 1] = double.NaN;
            }
            times.Sort();
            return times[1];
        }

        public static void Run(TestRunner t)
        {
            int sep = Enumerable.Range(0, N).Select(i => StringComparer.Ordinal.GetHashCode("part.missingMod\u0001" + Node(i))).Distinct().Count();
            int nul = Enumerable.Range(0, N).Select(i => StringComparer.Ordinal.GetHashCode("part.missingMod\u0000" + Node(i))).Distinct().Count();
            t.Info($"scene finding keys: {N} keys of one code hash to {sep} values with U+0001 between code and node, to {nul} with NUL (this runtime)");
            t.Equal(N, sep, "scene finding keys: keys of one code with U+0001 between code and node hash to as many values as keys");

            AddMs(false);   // warm-up
            double distinct = AddMs(false), one = AddMs(true), ratio = one / distinct;
            t.Info($"scene finding keys: {N} findings of {N} codes added in {distinct:F2} ms, of one code in {one:F2} ms; ratio {ratio:F2} (bar 3)");
            t.Check(ratio <= 3, "scene finding keys: findings of one code are added in at most three times the time of findings of as many codes (" + ratio.ToString("F2") + ")");

            // merging, Has and Remove find (code, node) as before; a null node is its own key
            var s = new SceneFindings();
            for (int i = 0; i < N; i++) s.Info("part.missingMod", Node(i), "first");
            s.Warning("part.missingMod", Node(17), "again");
            s.Info("part.missingMod", null, "scene");
            s.Info("part.missingMod", null, "scene again");
            s.Info("item.missing", Node(17), "another code");
            bool found = Enumerable.Range(0, N).All(i => s.Has("part.missingMod", Node(i)));
            t.Check(s.Count == N + 2 && s[17].Count == 2 && s[17].Severity == FindingSeverity.Warning && s[N].NodeId == null && s[N].Count == 2 && found
                    && s.Has("item.missing", Node(17)) && !s.Has("item.missing", Node(18)) && !s.Has("part.missingMod", "nosuchnode"),
                "scene finding keys: a repeat of (code, node) counts on the first finding; Has finds every (code, node) and no other");
            t.Check(s.Remove("part.missingMod", Node(17)) && !s.Has("part.missingMod", Node(17)) && s.Has("item.missing", Node(17)) && !s.Remove("part.missingMod", Node(17))
                    && s.Count == N + 1 && s.CountOf("part.missingMod") == N - 1 + 2,
                "scene finding keys: Remove takes exactly (code, node) out");
        }
    }
}
