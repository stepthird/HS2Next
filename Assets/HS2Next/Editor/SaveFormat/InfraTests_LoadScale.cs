// Scene load at scale (7.4a): item nodes with node-scope ext files (two per node). The ext files of every scope instance are
// found without testing every container entry once per instance: the load time of four times the nodes (and entries) grows
// about four times, not sixteen (median of three loads each); a load gives back exactly what was saved (the bytes of a save
// after the load, every node's ext files).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2Next.Api.Save;

namespace HS2Next.Save.Tests
{
    public static class InfraTests_LoadScale
    {
        static SceneContainer Scene(int nodes)
        {
            var s = InfraFixtures.SmallScene(0, nodes);
            foreach (var n in s.Scene.Nodes)
            {
                var d = new ExtScopeData(ExtScope.Node);
                var b = d.GetOrAdd("org.loadscale");
                b.Version = 1;
                b.Files["a.bin"] = InfraFixtures.Utf8("a " + n.Id);
                b.Files["sub/b.bin"] = InfraFixtures.Utf8("b " + n.Id);
                s.NodeExt[n.Id] = d;
            }
            return s;
        }

        static double LoadMs(byte[] file, out LoadResult<SceneContainer> last)
        {
            var ms = new List<double>();
            last = null;
            for (int k = 0; k < 3; k++)
            {
                var sw = Stopwatch.StartNew();
                last = SceneContainer.Load(file, InfraFixtures.LOpts());
                ms.Add(sw.Elapsed.TotalMilliseconds);
            }
            ms.Sort();
            return ms[1];
        }

        public static void Run(TestRunner t)
        {
            const int small = 1000, large = 4000;
            var o = InfraFixtures.Opts();
            byte[] fs = Scene(small).ToBytes(o), fl = Scene(large).ToBytes(o);
            LoadMs(fs, out _);   // warm-up (JIT)
            double ts = LoadMs(fs, out var ls), tl = LoadMs(fl, out var ll);
            int entries = ContainerReader.Read(fl).Entries.Count;
            double ratio = tl / ts;
            t.Info($"load of {small} nodes {ts:F1} ms, of {large} nodes ({entries} entries) {tl:F1} ms; ratio {ratio:F2} (linear 4, quadratic 16; bar 6)");
            t.Check(ls.Ok && ll.Ok && ll.Value.NodeExt.Count == large, "load scale: Present: both scenes load, every one of the " + large + " nodes has its ext data");
            t.Check(ratio <= 6, "load scale: four times the nodes load in at most six times the time (" + ratio.ToString("F2") + ")");
            if (!ll.Ok) return;
            // identical results
            var again = ll.Value.ToBytes(o);
            t.Check(again.SequenceEqual(fl), "load scale: a save after the load gives the same bytes (" + fl.Length + ")");
            int same = 0;
            foreach (var n in ll.Value.Scene.Nodes)
            {
                var blk = ll.Value.NodeExt.TryGetValue(n.Id, out var d) ? d.Get("org.loadscale") : null;
                if (blk != null && blk.Files.Count == 2 && blk.Files["a.bin"].SequenceEqual(InfraFixtures.Utf8("a " + n.Id)) && blk.Files["sub/b.bin"].SequenceEqual(InfraFixtures.Utf8("b " + n.Id))) same++;
            }
            t.Equal(large, same, "load scale: every node's ext files read back");
            using (var sha = System.Security.Cryptography.SHA256.Create())
                t.Info("load scale: the " + large + "-node file sha256 " + BitConverter.ToString(sha.ComputeHash(fl)).Replace("-", "").Substring(0, 16));
        }
    }
}
