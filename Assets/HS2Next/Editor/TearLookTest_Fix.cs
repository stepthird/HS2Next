// TearLookTest (Phase 7.3a, the owner's trial fix F1; the lead's rulings R1-R3 and R6 of 2026-11-13): a damage click never changes «Fray the hems»; «Mend all
// tears» and «Reset garment» leave the garment with no tear look; a file saved by the trial player (48ab14bb) with a click's frayHems loads as it is and is
// cured by «Mend all tears». Headless, on BR-Chan's top in both variants (the plain use at the origin; the panel's «Make cloth» with her root at (0, 10, 0)),
// each group from a new host (UndressTest's harness, parts LookH_F). Terms written before the first result:
//   QF1   cloth.damage's op at 0.5, 0.85 and 1.0 (seed DmSeedA, each from the untorn top, its entry undone after): frayHems false after the entry and no hem
//         vertex far from every tear holds a channel-6 distance under the far value (Present: one entry «Quick tear», operations > 0, far hem vertices > 0).
//         Control (after the 0.5 click): «Fray the hems» on by its switch's op -> the row's HemsFrayed > 0 and far hem vertices under the far value > 0
//   QF2   operations and small holes (a 0.5 click's, a hole stored as a shot's - headless has no shot rays - and cloth.holes' op's) and the switch on, then
//         «Mend all tears» (cloth.untear's op without last): Ok, one entry «Mend tears»; operations 0, small holes 0, frayHems false, no look row, no material
//         of the garment carries the mark, the copy has no channel 6 (as an untorn garment's); undo: the state before (equal state hash: the block's JSON, the
//         torn state, the row); redo: the state after the mend again
//   QF3   only «Fray the hems» on (no operation, no hole): «Mend all tears» Ok and not NothingToDo, one entry «Mend tears», frayHems false, no look row.
//         Control: with nothing of the three it answers NothingToDo and makes no entry
//   QF4   QF2's start, then «Reset garment» (cloth.reset's op): Ok, one entry «Cloth», the drape gone, operations 0, small holes 0, frayHems false, no look
//         row; undo: the state before (equal state hash)
//   QF5   the trial player's file Cache/fixtures_f1/click_frayhems_48ab14bb.hs2nscene (BR-Chan's top after a 50 % «Quick tear» through that player's panel;
//         absent: a counted WARN): the file's looks entry holds frayHems true (control: the old state is in the file); loaded, the garment has frayHems
//         true, HemsFrayed > 0 and far hem vertices under the far value > 0; «Mend all tears» then leaves operations 0, small holes 0, frayHems false and no
//         look row
// "Far": a hem vertex (a render vertex of a particle on a main-island boundary edge of the untorn drawn mesh: the row's tear edges with «Fray the hems» less
// those without) whose rest position lies more than 1.5 x the row's reach from every end of every other tear edge, so no tear edge is reachable from it and
// its channel-6 distance is the far value unless the hems themselves fray. Nothing is viewed.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>QF1's amounts.</summary>
    static readonly float[] FxAmounts = { 0.5f, 0.85f, 1f };

    /// <summary>QF5's file (gitignored development input, written by the trial player 48ab14bb).</summary>
    static string FxFixture => Path.Combine(ContentSettings.ProjectRoot, "Cache", "fixtures_f1", "click_frayhems_48ab14bb.hs2nscene");

    static ExecuteOptions FxUser => ExecuteOptions.From(CommandSource.User);

    /// <summary>The garment's «Fray the hems» as its look entry holds it (false without an entry).</summary>
    static bool FxFray(Host h, string k, ClothGarmentKey key)
    {
        var e = BlockOf(h, k).FindLook(key);
        return e != null && ClothValues.Look(e.Values, key.Part, key.Renderer).FrayHems;
    }

    static int FxHoles(Host h, string k, ClothGarmentKey key, string from = null) =>
        BlockOf(h, k).FindLook(key)?.Holes.Count(x => from == null || x.From == from) ?? 0;

    /// <summary>
    /// The hems' fray far from every tear (this file's head): the row's HemsFrayed, the hem render vertices, those far from every other tear edge and of these how
    /// many hold a channel-6 distance under the far value. Without a row or a stream: nothing drawn (far vertices counted on the source, none under the far value).
    /// </summary>
    static (int hemsFrayed, int hemVerts, int far, int farUnder, string why) FxFar(Host h, string k, ClothGarmentKey key)
    {
        var inst = Inst(h, k, key);
        if (inst?.Sim == null) return (0, 0, 0, 0, "no instance");
        var r = LookRow(h, k, key);
        var source = inst.SourceArrays;
        var torn = inst.IsTorn ? inst.Torn : new ClothTornMesh(source);
        var removed = inst.IsTorn ? inst.RemovedSource : inst.Removed;
        var weld = inst.Sim.Graph.RenderToParticle.ToArray();
        int m = torn.VertexCount;
        if (weld.Length != m) return (0, 0, 0, 0, "weld " + weld.Length + " for " + m + " vertices");
        var s = r?.Stream;
        if (s != null && s.Length != 4 * m) return (0, 0, 0, 0, "stream " + s.Length / 4 + " for " + m + " vertices");
        var eNo = ClothLookDerive.TearEdges(source, torn, weld, removed, false);
        var eYes = ClothLookDerive.TearEdges(source, torn, weld, removed, true);
        var tear = new HashSet<long>();
        for (int i = 0; i < eNo.Count; i++) tear.Add(((long)eNo.A[i] << 32) | (uint)eNo.B[i]);
        var hemP = new HashSet<int>();
        for (int i = 0; i < eYes.Count; i++)
        {
            long q = ((long)eYes.A[i] << 32) | (uint)eYes.B[i];
            if (tear.Contains(q)) continue;
            hemP.Add(eYes.A[i]);
            hemP.Add(eYes.B[i]);
        }
        int np = 0;
        foreach (int p in weld) np = Math.Max(np, p + 1);
        var rep0 = Enumerable.Repeat(-1, np).ToArray();
        var verts = new List<int>[np];
        for (int v = 0; v < m; v++)
        {
            int p = weld[v];
            if (rep0[p] < 0) rep0[p] = v;
            (verts[p] ??= new List<int>()).Add(v);
        }
        Vector3 Rest(int v) => new Vector3(torn.Position(v, 0), torn.Position(v, 1), torn.Position(v, 2));
        var ends = new HashSet<int>();
        for (int i = 0; i < eNo.Count; i++) { ends.Add(eNo.A[i]); ends.Add(eNo.B[i]); }
        var endPos = ends.Where(p => rep0[p] >= 0).Select(p => Rest(rep0[p])).ToList();
        double reach = r != null && r.Reach > 0 ? r.Reach : ClothValues.Look(BlockOf(h, k).FindLook(key)?.Values, key.Part, key.Renderer).DMax;
        double lim2 = 1.5 * reach * 1.5 * reach;
        int hemVerts = 0, far = 0, farUnder = 0;
        foreach (int p in hemP)
        {
            if (rep0[p] < 0) continue;
            var x = Rest(rep0[p]);
            double best = double.PositiveInfinity;
            foreach (var e in endPos) best = Math.Min(best, ((double)x.x - e.x) * (x.x - e.x) + ((double)x.y - e.y) * (x.y - e.y) + ((double)x.z - e.z) * (x.z - e.z));
            foreach (int v in verts[p])
            {
                hemVerts++;
                if (best <= lim2) continue;
                far++;
                if (s != null && s[4 * v + 3] < ClothLookDerive.Far) farUnder++;
            }
        }
        return (r?.Edges?.HemsFrayed ?? 0, hemVerts, far, farUnder, null);
    }

    static string FxFarText((int hemsFrayed, int hemVerts, int far, int farUnder, string why) f) =>
        f.why ?? $"HemsFrayed {f.hemsFrayed}; hem vertices {f.hemVerts}, far from every tear {f.far}, of them under the far value {f.farUnder}";

    /// <summary>The garment's state as a hash: the character's cloth block (its JSON), the torn state (log, offsets, the copy and its channel 6, the holes), the row.</summary>
    static string FxState(Host h, string k, ClothGarmentKey key)
    {
        var row = LookRow(h, k, key);
        string text = BlockOf(h, k).ToJson() + "\n" + TornState(h, k, key) + "\nrow " + (row == null ? "none" : row.Mark + " " + row.MarkedMaterials + " " + row.Holes.Count);
        using (var sha = SHA256.Create()) return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Take(12).Select(b => b.ToString("x2")));
    }

    /// <summary>The garment's renderer is there and no material of it carries the mark.</summary>
    static bool FxMarkOff(Host h, string k, ClothGarmentKey key)
    {
        var smr = SmrOf(h, k, key);
        return smr && !MaterialSig(smr).Contains("mark=on");
    }

    /// <summary>cloth.damage's op (StudioOps.UndressDamage) at <paramref name="amount"/>, waited by real time; the run.</summary>
    static DrapeRun FxDamage(Host h, string k, ClothGarmentKey key, float amount, out OpResult r)
    {
        r = h.Ops.UndressDamage(k, key.Part, key.Renderer, amount, DmSeedA, false, FxUser);
        var run = r.Ok ? r.Value as DrapeRun : null;
        if (run != null) h.Until(() => run.Done, 180);
        MendSettle(h, k, key);
        return run;
    }

    /// <summary>«Fray the hems» by its switch's op (StudioOps.UndressLook; one entry «Tear look»); null or why not.</summary>
    static string FxSwitch(Host h, string k, ClothGarmentKey key, bool on)
    {
        var r = h.Ops.UndressLook(k, key.Part, key.Renderer, new JObject { [ClothValues.FrayHems] = on }, null, FxUser);
        MendSettle(h, k, key);
        return r.Ok ? null : r.Code + " " + r.Message;
    }

    /// <summary>QF2 / QF4's start: a 0.5 click, a hole stored as a shot's, cloth.holes' hole and «Fray the hems» on; null or why not.</summary>
    static string FxStart(Host h, string k, ClothGarmentKey key)
    {
        var run = FxDamage(h, k, key, 0.5f, out var r);
        if (!r.Ok || run == null || run.ErrorCode != null) return "the click: " + (r.Ok ? run?.ErrorCode + " " + run?.Error : r.Code + " " + r.Message);
        var sa = Inst(h, k, key).SourceArrays;
        int v = sa.VertexCount / 3;
        LookEdit(h, k, key, e =>
        {
            ClothLooks.AddHole(e, ClothSmallHole.Of(sa.Positions[3 * v], sa.Positions[3 * v + 1], sa.Positions[3 * v + 2], 0.05f, 901, ClothSmallHole.FromShot), out _);
            return null;
        });
        FrontLine(h, k, key, 0.1f, 0.3f, 3, out int front);
        var at = Here(h, k, key)[front];
        var hr = h.Ops.UndressHoles(k, key.Part, key.Renderer, new List<UndressHoleAdd> { new UndressHoleAdd { At = at, Radius = 0.04f, Seed = 902 } }, null, false, FxUser);
        MendSettle(h, k, key);
        if (!hr.Ok) return "cloth.holes: " + hr.Code + " " + hr.Message;
        return FxSwitch(h, k, key, true);
    }

    static void LookH_F1_ClickFray()
    {
        Group("QF1", "a damage click never sets «Fray the hems»: cloth.damage at 0.5, 0.85 and 1.0 leaves frayHems false and no far hem frayed; control: the switch frays them", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) { Check("QF1" + vt + ": the top as cloth", false, "none"); continue; }
                    foreach (float a in FxAmounts)
                    {
                        int e0 = Entries(h);
                        var run = FxDamage(h, k, key, a, out var r);
                        int ops = Inst(h, k, key)?.TearOperations ?? 0;
                        bool fray = FxFray(h, k, key);
                        var f = FxFar(h, k, key);
                        bool present = r.Ok && run != null && run.ErrorCode == null && Entries(h) == e0 + 1 && Top(h) == StudioOps.Labels.ClothQuickTear && ops > 0 && f.far > 0;
                        Check($"QF1{vt} {F(a, 2)}: frayHems false after the click's entry and 0 far hem vertices under the far value (Present: one entry «Quick tear», operations > 0, far hem vertices > 0)",
                              present && !fray && f.farUnder == 0,
                              $"{(r.Ok ? run?.ErrorCode : r.Code + " " + r.Message)}; entries +{Entries(h) - e0} «{Top(h)}», operations {ops}, small holes {FxHoles(h, k, key)}, frayHems {fray}; {FxFarText(f)}");
                        if (a == 0.5f)
                        {
                            string sw = FxSwitch(h, k, key, true);
                            var fc = FxFar(h, k, key);
                            Check($"QF1{vt} control: «Fray the hems» on by its switch frays the far hems (HemsFrayed > 0, far hem vertices under the far value > 0)",
                                  sw == null && FxFray(h, k, key) && fc.hemsFrayed > 0 && fc.farUnder > 0, $"{sw ?? "ok"}; entry «{Top(h)}»; {FxFarText(fc)}");
                            DmUndo(h);
                            MendSettle(h, k, key);
                        }
                        DmUndo(h);
                        MendSettle(h, k, key);
                        if ((Inst(h, k, key)?.TearOperations ?? -1) != 0) { Check($"QF1{vt} {F(a, 2)}: the click undone", false, "operations " + (Inst(h, k, key)?.TearOperations ?? -1)); break; }
                    }
                }
                finally { h.Dispose(); }
            }
        });
    }

    static void LookH_F2_MendAll()
    {
        Group("QF2", "«Mend all tears» leaves no tear look: operations, every small hole (a click's, a shot's, cloth.holes') and «Fray the hems»; undo and redo", () =>
        {
            bool declared = MarkDeclared;
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) { Check("QF2" + vt + ": the top as cloth", false, "none"); continue; }
                    string why = FxStart(h, k, key);
                    int ops0 = Inst(h, k, key)?.TearOperations ?? 0, dmg = FxHoles(h, k, key, ClothSmallHole.FromDamage), shot = FxHoles(h, k, key, ClothSmallHole.FromShot);
                    int all0 = FxHoles(h, k, key);
                    var row0 = LookRow(h, k, key);
                    string s0 = FxState(h, k, key);
                    bool present = why == null && ops0 > 0 && dmg > 0 && shot == 1 && all0 == dmg + 2 && FxFray(h, k, key) && row0 != null && (!declared || row0.MarkedMaterials > 0);
                    Check($"QF2{vt}: Present: operations, the click's, a shot's and cloth.holes' small holes, «Fray the hems» on, a look row{(declared ? " with the mark" : "")}", present,
                          $"{why ?? "ok"}; operations {ops0}, small holes {all0} (damage {dmg}, shot {shot}), frayHems {FxFray(h, k, key)}, row {(row0 == null ? "none" : row0.Mark + " " + row0.MarkedMaterials)}");
                    int e0 = Entries(h);
                    var m = h.Ops.UndressUntear(k, key.Part, key.Renderer, false, FxUser);
                    MendSettle(h, k, key);
                    var inst = Inst(h, k, key);
                    string s1 = FxState(h, k, key);
                    Check($"QF2{vt}: «Mend all tears» Ok, one entry «Mend tears»; operations 0, small holes 0, frayHems false, no look row, no material marked, no channel 6 on the copy",
                          m.Ok && m.Status == CommandStatus.Ok && Entries(h) == e0 + 1 && Top(h) == StudioOps.Labels.ClothMend && inst != null && inst.TearOperations == 0 && FxHoles(h, k, key) == 0 &&
                          !FxFray(h, k, key) && LookRow(h, k, key) == null && FxMarkOff(h, k, key) && !HasChannel6(inst.Copy),
                          $"{m.Status} {m.Code}; entries +{Entries(h) - e0} «{Top(h)}»; operations {inst?.TearOperations}, small holes {FxHoles(h, k, key)}, frayHems {FxFray(h, k, key)}, row {(LookRow(h, k, key) == null ? "none" : "kept")}, " +
                          $"marked {(FxMarkOff(h, k, key) ? "none" : "some")}, channel 6 {(inst != null && HasChannel6(inst.Copy))}");
                    var u = h.Session.Commands.Undo();
                    MendSettle(h, k, key);
                    string su = FxState(h, k, key);
                    Check($"QF2{vt}: undo gives the torn, holed, frayed state back (equal state hash)", u.Ok && su == s0 && (Inst(h, k, key)?.TearOperations ?? 0) == ops0 && FxHoles(h, k, key) == all0 && FxFray(h, k, key),
                          $"undo {u.Code ?? "ok"}; {su} against {s0}");
                    var rd = h.Session.Commands.Redo();
                    MendSettle(h, k, key);
                    string sr = FxState(h, k, key);
                    Check($"QF2{vt}: redo mends it again (equal state hash to after the mend)", rd.Ok && sr == s1 && LookRow(h, k, key) == null, $"redo {rd.Code ?? "ok"}; {sr} against {s1}");
                }
                finally { h.Dispose(); }
            }
        });
        Group("QF3", "«Mend all tears» on a cloth garment with only «Fray the hems»: Ok, not NothingToDo; with nothing of the three: NothingToDo (control)", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) { Check("QF3" + vt + ": the top as cloth", false, "none"); continue; }
                    int e0 = Entries(h);
                    var n = h.Ops.UndressUntear(k, key.Part, key.Renderer, false, FxUser);
                    MendSettle(h, k, key);
                    Check($"QF3{vt} control: nothing of the three -> NothingToDo, no entry", n.Ok && n.Status == CommandStatus.NoOp && Entries(h) == e0, $"{n.Status} {n.Code}; entries +{Entries(h) - e0}");
                    string sw = FxSwitch(h, k, key, true);
                    var row = LookRow(h, k, key);
                    bool present = sw == null && (Inst(h, k, key)?.TearOperations ?? -1) == 0 && FxHoles(h, k, key) == 0 && FxFray(h, k, key) && row != null && (row.Edges?.HemsFrayed ?? 0) > 0;
                    Check($"QF3{vt}: Present: only «Fray the hems» on (no operation, no small hole; a row whose hems fray)", present,
                          $"{sw ?? "ok"}; operations {Inst(h, k, key)?.TearOperations}, small holes {FxHoles(h, k, key)}, frayHems {FxFray(h, k, key)}, HemsFrayed {row?.Edges?.HemsFrayed}");
                    int e1 = Entries(h);
                    var m = h.Ops.UndressUntear(k, key.Part, key.Renderer, false, FxUser);
                    MendSettle(h, k, key);
                    Check($"QF3{vt}: «Mend all tears» Ok (not NothingToDo), one entry «Mend tears», frayHems false, no look row",
                          m.Ok && m.Status == CommandStatus.Ok && Entries(h) == e1 + 1 && Top(h) == StudioOps.Labels.ClothMend && !FxFray(h, k, key) && LookRow(h, k, key) == null,
                          $"{m.Status} {m.Code}; entries +{Entries(h) - e1} «{Top(h)}»; frayHems {FxFray(h, k, key)}, row {(LookRow(h, k, key) == null ? "none" : "kept")}");
                }
                finally { h.Dispose(); }
            }
        });
        Group("QF4", "«Reset garment» drops the drape and the tear look (small holes, «Fray the hems»); one entry «Cloth»; undo restores everything", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) { Check("QF4" + vt + ": the top as cloth", false, "none"); continue; }
                    string why = FxStart(h, k, key);
                    int ops0 = Inst(h, k, key)?.TearOperations ?? 0, all0 = FxHoles(h, k, key);
                    string drape0 = BlockOf(h, k).Find(key)?.Drape;
                    string s0 = FxState(h, k, key);
                    Check($"QF4{vt}: Present: QF2's start (operations, small holes, «Fray the hems», a drape)", why == null && ops0 > 0 && all0 > 0 && FxFray(h, k, key) && drape0 != null,
                          $"{why ?? "ok"}; operations {ops0}, small holes {all0}, frayHems {FxFray(h, k, key)}, drape {drape0 ?? "none"}");
                    int e0 = Entries(h);
                    var r = h.Ops.ClothReset(k, key.Part, key.Renderer, FxUser);
                    MendSettle(h, k, key);
                    Check($"QF4{vt}: «Reset garment» Ok, one entry «Cloth»; the drape gone, operations 0, small holes 0, frayHems false, no look row",
                          r.Ok && r.Status == CommandStatus.Ok && Entries(h) == e0 + 1 && Top(h) == StudioOps.Labels.Cloth && BlockOf(h, k).Find(key)?.Drape == null &&
                          (Inst(h, k, key)?.TearOperations ?? -1) == 0 && FxHoles(h, k, key) == 0 && !FxFray(h, k, key) && LookRow(h, k, key) == null,
                          $"{r.Status} {r.Code}; entries +{Entries(h) - e0} «{Top(h)}»; drape {BlockOf(h, k).Find(key)?.Drape ?? "none"}, operations {Inst(h, k, key)?.TearOperations}, " +
                          $"small holes {FxHoles(h, k, key)}, frayHems {FxFray(h, k, key)}, row {(LookRow(h, k, key) == null ? "none" : "kept")}");
                    var u = h.Session.Commands.Undo();
                    MendSettle(h, k, key);
                    string su = FxState(h, k, key);
                    Check($"QF4{vt}: undo restores the drape, the holes and «Fray the hems» (equal state hash)", u.Ok && su == s0 && FxFray(h, k, key) && FxHoles(h, k, key) == all0,
                          $"undo {u.Code ?? "ok"}; {su} against {s0}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    static void LookH_F3_Fixture()
    {
        Group("QF5", "the trial player's file with a click's frayHems loads as it is (frayed hems) and «Mend all tears» cures it", () =>
        {
            string path = FxFixture;
            if (!File.Exists(path)) { Warn("QF5: development input absent: Cache/fixtures_f1/" + Path.GetFileName(path)); return; }
            bool inFile = false;
            using (var fs = File.OpenRead(path))
            using (var z = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                var entry = z.GetEntry("scene.json");
                string json;
                using (var sr = new StreamReader(entry.Open(), Encoding.UTF8)) json = sr.ReadToEnd();
                var doc = JObject.Parse(json);
                inFile = doc.Descendants().OfType<JProperty>().Where(p => p.Name == "looks" && p.Value is JArray)
                            .SelectMany(p => (JArray)p.Value).OfType<JObject>().Any(e => (string)e["renderer"] == TopRenderer && e["values"]?.Value<bool?>("frayHems") == true);
            }
            Check("QF5 control: the file's looks entry of her top holds frayHems true (the old state is in the file)", inFile, Path.GetFileName(path));
            var h = NewHost();
            try
            {
                h.Ok(new { cmd = "scene.load", path }, "scene.load " + Path.GetFileName(path));
                h.Frames(3);
                string k = OnlyChara(h);
                var w = k == null ? null : Worn(h, k, "clothes:top", TopRenderer);
                if (w == null) { Check("QF5: her top is worn", false, "none"); return; }
                var key = w.Key;
                h.Ok(new { cmd = "chara.motion", key = k, physics = false, look = false }, "QF5: physics and look off");
                h.Until(() => h.Part.Instance(k, key) != null && h.Part.Busy(k) == ClothBusy.None, 60);
                MendSettle(h, k, key);
                int ops0 = Inst(h, k, key)?.TearOperations ?? -1, holes0 = FxHoles(h, k, key);
                var f = FxFar(h, k, key);
                Check("QF5: loaded as it is: frayHems true, HemsFrayed > 0, far hem vertices under the far value > 0 (Present: operations > 0, small holes > 0)",
                      FxFray(h, k, key) && f.hemsFrayed > 0 && f.farUnder > 0 && ops0 > 0 && holes0 > 0, $"operations {ops0}, small holes {holes0}, frayHems {FxFray(h, k, key)}; {FxFarText(f)}");
                var m = h.Ops.UndressUntear(k, key.Part, key.Renderer, false, FxUser);
                MendSettle(h, k, key);
                Check("QF5: «Mend all tears» cures it: Ok, operations 0, small holes 0, frayHems false, no look row",
                      m.Ok && m.Status == CommandStatus.Ok && (Inst(h, k, key)?.TearOperations ?? -1) == 0 && FxHoles(h, k, key) == 0 && !FxFray(h, k, key) && LookRow(h, k, key) == null,
                      $"{m.Status} {m.Code} {m.Message}; operations {Inst(h, k, key)?.TearOperations}, small holes {FxHoles(h, k, key)}, frayHems {FxFray(h, k, key)}, row {(LookRow(h, k, key) == null ? "none" : "kept")}");
            }
            finally { h.Dispose(); }
        });
    }
}
