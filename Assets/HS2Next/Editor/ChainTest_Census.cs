// ChainTest.census (IL1, a -Full row, 3.3 S0-1b): the neighbour rule over every census part, built from the install's
// bundles at run time (the prefab at the origin; each enabled DynamicBone built as the HS2 chain builds it on the prefab's own bones, as Step 0's
// census records were): ring / bundle / none judged against S0-1b's 170 / 305 / 193; pairs and constraints printed beside 3,391 / 8,915, not judged
// (the product's build differs from the census's prefab TRS on some parts, the lead's ruling of 14:4x); every part's result is written to
// Spike/out/chain/chain_census_parts.csv for the offline comparison with the census records (the exact S0-1b equality on the records is R's
// Mono check, quoted in the line). The part list is a
// development input: Cache/chain/census_parts.txt (Tools/chain_census_parts.py writes it from Step 0's records; keys only). An absent or short list
// does not start the row (WARN); a present list must give its 668 parts built, else FAIL with the keys that failed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using HS2Next.Content;
using HS2Next.Motion.DynamicBones;
using HS2Next.Scenes.Runtime;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

public static partial class ChainTest
{
    public const int CensusParts = 668, CensusRing = 170, CensusBundle = 305, CensusNone = 193, CensusPairs = 3391, CensusConstraints = 8915;
    static string CensusList => Arg("-census") ?? Path.Combine(ContentSettings.ProjectRoot, "Cache", "chain", "census_parts.txt");

    // origin: ChainBench.cs (K's Prefab), copied by the lead's ruling of 2026-11-17 14:3x; a later cleanup may merge them
    static GameObject CensusPrefab(ContentCatalog gd, string part, out string why)
    {
        why = null;
        var f = part.Split('|');
        if (f.Length == 4 && f[0] == "extra" && f[1] == "abdata")
        {
            // a game asset with no list entry (Tools/chain_census_parts.py: extra|abdata|<bundle path>|<asset>), from abdata (a zipmod's redirect followed)
            var x = gd.LoadAsset<GameObject>(f[2], f[3]);
            if (!x) why = "abdata asset not loaded " + f[2] + "/" + f[3];
            return x;
        }
        if (f.Length < 3 || !int.TryParse(f[0], out int cat)) { why = "not a part key"; return null; }
        ContentId id;
        try { id = ContentId.Parse(f[1]); }
        catch (Exception e) { why = "ref " + f[1] + ": " + e.GetType().Name; return null; }
        var e2 = gd.GetEntry(cat, id);
        if (e2 == null) { why = "no list entry " + f[0] + "|" + f[1]; return null; }
        var p = gd.LoadAsset<GameObject>(e2, "MainAB", "MainData");
        if (p && p.name != f[2]) { var p2 = gd.LoadAsset<GameObject>(e2, "MainAB", "MainData02"); if (p2 && p2.name == f[2]) p = p2; }
        if (!p) why = "prefab not loaded " + e2["MainAB"] + "/" + e2["MainData"];
        else if (p.name != f[2]) why = "prefab " + p.name + " (the census names " + f[2] + ")";
        return p;
    }

    public static void RunCensus()
    {
        Begin();
        var sw = Stopwatch.StartNew();
        current = "IL1";
        rep.AppendLine($"ChainTest.census (Unity {Application.unityVersion})");
        rep.AppendLine();
        rep.AppendLine("== IL1 the neighbour rule over the census parts built from the install: counts against S0-1b");
        var list = File.Exists(CensusList) ? File.ReadAllLines(CensusList).Where(l => l.Length > 0 && !l.StartsWith("#", StringComparison.Ordinal)).ToList() : new List<string>();
        if (list.Count < CensusParts)
        {
            Warn($"not started: development input absent ({CensusList}: {list.Count} parts, {CensusParts} needed; Tools/chain_census_parts.py writes it)");
            End(Arg("-report") ?? Path.Combine(OutDir, "chain_census_report.txt"), sw, "ChainTest.RunCensus (headless)");
            return;
        }
        var head = new System.Text.StringBuilder();
        var gd = CardResolveTest.BuildDb(head);
        int ring = 0, bundle = 0, none = 0, pairs = 0, cons = 0, built = 0;
        var csv = new System.Text.StringBuilder().AppendLine("part,class,strands,pairs,constraints,largestGap");
        var failed = new List<string>();
        var go = new List<GameObject>();
        try
        {
            int n = 0;
            foreach (var part in list)
            {
                var prefab = CensusPrefab(gd, part, out string why);
                if (!prefab) { failed.Add(part + ": " + why); continue; }
                var item = Object.Instantiate(prefab);
                go.Add(item);
                try
                {
                    var stage = new DynamicBoneStage(new DynamicBoneOptions { FrameLocked = true });
                    var parent = new List<int>(); var names = new List<string>(); var xs = new List<double>(); var ys = new List<double>(); var zs = new List<double>();
                    foreach (var db in item.GetComponentsInChildren<global::DynamicBone>(true))
                    {
                        if (!db.enabled) continue;
                        var c = stage.Add(db, DynamicBoneCategory.Other);
                        if (c.ParticleCount < 2) continue;
                        int b = parent.Count;
                        for (int i = 0; i < c.ParticleCount; i++)
                        {
                            int pp = c.Parent(i);
                            parent.Add(pp >= 0 ? b + pp : -1);
                            var t = c.ParticleTransform(i);
                            names.Add(t ? t.name : null);
                            Vector3 x = t ? t.position : c.ParticleTransform(pp).TransformPoint(c.EndOffset(i));
                            xs.Add(x.x); ys.Add(x.y); zs.Add(x.z);
                        }
                    }
                    if (parent.Count == 0) { failed.Add(part + ": no chain of two or more particles"); continue; }
                    var strands = ChainNeighbours.Strands(parent, names, xs, ys, zs);
                    var set = ChainNeighbours.Rule(strands, 2.0);
                    if (set.Rule == ChainNeighbourRule.Ring) ring++;
                    else if (set.Rule == ChainNeighbourRule.Bundle) bundle++;
                    else none++;
                    pairs += set.Pairs.Count;
                    cons += set.Constraints.Count;
                    built++;
                    string cls = set.Rule == ChainNeighbourRule.Ring ? "ring" : set.Rule == ChainNeighbourRule.Bundle ? "bundle" : set.CoincidentOnly ? "none (coincident only)" : "none";
                    csv.Append('"').Append(part.Replace("\"", "\"\"")).Append("\",").Append(cls).Append(',').Append(strands.Count).Append(',').Append(set.Pairs.Count).Append(',')
                       .Append(set.Constraints.Count).Append(',').Append(set.LargestGap.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)).AppendLine();
                }
                finally
                {
                    Object.DestroyImmediate(item);
                    go.Remove(item);
                }
                if (++n % 100 == 0) { gd.UnloadAll(); Resources.UnloadUnusedAssets(); }
            }
        }
        catch (Exception e) { Check("the census run (exception)", false, e.ToString()); }
        finally { foreach (var g in go) if (g) Object.DestroyImmediate(g); }
        Info($"source {CensusList}: {list.Count} parts; built {built}; failed {failed.Count}");
        foreach (var f in failed.Take(40)) Info("  not built: " + f);
        Check($"every listed part built ({built} of {list.Count}, {CensusParts} expected)", built == CensusParts && failed.Count == 0, failed.Count > 0 ? string.Join("; ", failed.Take(8)) : "");
        File.WriteAllText(Path.Combine(OutDir, "chain_census_parts.csv"), csv.ToString(), new System.Text.UTF8Encoding(false));
        Check($"IL1: ring {ring} / bundle {bundle} / none {none} = S0-1b's {CensusRing} / {CensusBundle} / {CensusNone} (pairs {pairs} beside {CensusPairs}, constraints {cons} beside {CensusConstraints}: printed, not judged; " +
              "the census records' exact equality, pairs and constraints included: R's Mono check of 2026-11-17 13:51 on scan74.jsonl; per-part results in chain_census_parts.csv)",
              ring == CensusRing && bundle == CensusBundle && none == CensusNone, "");
        End(Arg("-report") ?? Path.Combine(OutDir, "chain_census_report.txt"), sw, "ChainTest.RunCensus (headless)");
        gd?.UnloadAll();
        Debug.Log($"CHAIN CENSUS DONE: {passes} PASS, {fails} FAIL");
        if (fails > 0) TestExit.Exit(1);
    }
}
