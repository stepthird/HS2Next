// The key under which a transaction's commit counts field changes as repeats (Transaction.DedupeKey, 7.4a): kind, node and
// path with U+0001 between them, not NUL - Unity's Mono stops a string's hash at a NUL, so every change of one kind had one
// hash and a commit of n changes took n^2 time in the Editor and the player. Here: the key partitions a made-up list of
// changes exactly as the NUL key of 1.4 did (same classes, same first members kept); keys of one kind hash to as many values
// as there are keys; 8,000 keys of one kind are put in a set in at most three times the time of 8,000 keys of the same
// parts with the node first (the control: a difference at the start hashes apart in every runtime; median of three each).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace HS2Next.Scenes.Tests
{
    using HS2Next.Save.Tests;

    public static class SceneTests_DedupeKey74a
    {
        const int N = 8000;

        /// <summary>The key of 1.4 (before 7.4a): NUL between kind, node and path.</summary>
        static string OldKey(SceneChange c) => (int)c.Kind + "\u0000" + c.NodeId + "\u0000" + c.Path;

        static string Id(int i) => (0xde000 + i).ToString("x32");

        static List<SceneChange> MadeUp()
        {
            string a = Id(1), b = Id(2), c = Id(3);
            var l = new List<SceneChange>
            {
                new SceneChange(SceneChangeKind.NodeChanged, a, "transform.pos"),
                new SceneChange(SceneChangeKind.NodeChanged, a, "transform.pos"),          // a repeat
                new SceneChange(SceneChangeKind.NodeChanged, a, "transform"),              // a prefix path: its own class
                new SceneChange(SceneChangeKind.NodeChanged, a, "transform.posX"),         // a longer path: its own class
                new SceneChange(SceneChangeKind.NodeChanged, b, "transform.pos"),
                new SceneChange(SceneChangeKind.NodeChanged, a, null),
                new SceneChange(SceneChangeKind.NodeChanged, a, ""),                       // null and "" are one class, as before
                new SceneChange(SceneChangeKind.SceneChanged, null, "env.sky"),
                new SceneChange(SceneChangeKind.SceneChanged, null, "env.sky"),
                new SceneChange(SceneChangeKind.SceneChanged, "", "env.sky"),              // null and "" node: one class, as before
                new SceneChange(SceneChangeKind.AppearanceChanged, a),
                new SceneChange(SceneChangeKind.AppearanceChanged, a),
                new SceneChange(SceneChangeKind.NodeAdded, c),
                new SceneChange(SceneChangeKind.NodeRemoved, c),
                new SceneChange(SceneChangeKind.NodeMoved, c, null, a, "k_f_head_00", 2),
                new SceneChange(SceneChangeKind.NodeMoved, c, null, b, null, 0),         // the old parent is not part of the key
                new SceneChange(SceneChangeKind.NodeChanged, "ab", "c.d"),
                new SceneChange(SceneChangeKind.NodeChanged, "a", "bc.d"),                // node / path boundary moved
                new SceneChange(SceneChangeKind.NodeChanged, c, "chara.wet.stains[2].look.amount"),
                new SceneChange(SceneChangeKind.NodeChanged, c, "chara.wet.stains[2].look.amount"),
                new SceneChange(SceneChangeKind.NodeChanged, c, "chara.wet.stains[12].look.amount"),
            };
            for (int i = 0; i < 40; i++) l.Add(new SceneChange((SceneChangeKind)(i % 6), Id(100 + i % 7), i % 5 == 0 ? null : "f" + (i % 3)));
            return l;
        }

        static List<int> Kept(List<SceneChange> l, Func<SceneChange, string> key)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var r = new List<int>();
            for (int i = 0; i < l.Count; i++) if (seen.Add(key(l[i]))) r.Add(i);
            return r;
        }

        static double SetMs(List<string> keys)
        {
            var times = new List<double>();
            for (int k = 0; k < 3; k++)
            {
                var sw = Stopwatch.StartNew();
                var s = new HashSet<string>(StringComparer.Ordinal);
                foreach (var x in keys) s.Add(x);
                times.Add(sw.Elapsed.TotalMilliseconds);
                if (s.Count != keys.Count) times[times.Count - 1] = double.NaN;
            }
            times.Sort();
            return times[1];
        }

        public static void Run(TestRunner t)
        {
            // the same partition as the key of 1.4: for every pair, old keys equal exactly when new keys are; the same members kept
            var l = MadeUp();
            int pairs = 0, differ = 0;
            for (int i = 0; i < l.Count; i++)
                for (int j = 0; j < l.Count; j++)
                {
                    pairs++;
                    if ((OldKey(l[i]) == OldKey(l[j])) != (Transaction.DedupeKey(l[i]) == Transaction.DedupeKey(l[j]))) differ++;
                }
            var keptOld = Kept(l, OldKey);
            var keptNew = Kept(l, Transaction.DedupeKey);
            t.Check(differ == 0 && keptOld.SequenceEqual(keptNew) && keptOld.Count < l.Count,
                $"dedupe key: {l.Count} made-up changes, {pairs} pairs: the same classes as the key of 1.4 ({differ} pairs differ), the same {keptNew.Count} kept");

            // the runtime's string hash over the keys of one kind
            var changes = Enumerable.Range(0, N).Select(i => new SceneChange(SceneChangeKind.NodeChanged, Id(1000 + i), "transform.pos")).ToList();
            var keys = changes.Select(Transaction.DedupeKey).ToList();
            int distinct = keys.Select(k => StringComparer.Ordinal.GetHashCode(k)).Distinct().Count();
            int nul = changes.Select(OldKey).Select(k => StringComparer.Ordinal.GetHashCode(k)).Distinct().Count();
            t.Info($"dedupe key: {N} changes of one kind hash to {distinct} values with the key in use, to {nul} with the NUL key of 1.4 (this runtime)");
            t.Equal(N, distinct, "dedupe key: keys of one kind hash to as many values as keys");

            // a set of the keys of one kind against the control: the same parts with the node first
            var control = changes.Select(c => c.NodeId + "|" + (int)c.Kind + "|" + c.Path).ToList();
            SetMs(control);   // warm-up
            double tc = SetMs(control), tk = SetMs(keys), ratio = tk / tc;
            t.Info($"dedupe key: a set of {N} keys of one kind {tk:F2} ms, of the control (node first) {tc:F2} ms; ratio {ratio:F2} (bar 3)");
            t.Check(ratio <= 3, "dedupe key: the keys of one kind go into a set in at most three times the time of the control (" + ratio.ToString("F2") + ")");
        }
    }
}
