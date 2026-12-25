// TearLookTest (Phase 7.3a, the owner's trial fix F3; the lead's rulings R1-R3 of 2026-11-14): the edge band («Edge band (mm)», edgeBand) is 0 by default and in
// both presets, so a torn edge draws no dark outline; a band set by the slider still draws. Headless, on BR-Chan's top in both variants (UndressTest's harness,
// part LookH_F4). Terms written before the first result:
//   QF9   after a 0.5 click with the look never touched: cloth.look reads edgeBand 0, the look entry stores no edgeBand member, the row's values carry band 0 and
//         every marked material's _HS2TearRag.w is 0 (the materials only when the mark is declared; Present: operations > 0, a look row). «Fine» and «Bold» (the
//         preset op, one entry «Tear look» each when something changes) each leave edgeBand 0 and store no edgeBand member. Control: cloth.look's op with
//         edgeBand 0.015 stores 0.015 and the row's values and the marked materials carry 0.015. R2: a stored 0.004 (what the 51ce8130 player's «Fine» wrote)
//         acts as 0.004; «Fine» pressed again takes it out (edgeBand 0, no member); stored 0.004 again, the slider's value 0 takes it out too
//   QF9F  F1's trial fixture (Cache/fixtures_f1/click_frayhems_48ab14bb.hs2nscene: BR-Chan's top after a «Quick tear» by the trial player, the look never touched;
//         absent: a counted WARN): its look entry stores no edgeBand member (control: the entry is there with small holes); loaded, the top acts with edgeBand 0
//         and its row's values carry band 0
// Nothing is viewed.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class UndressTest
{
    static readonly int BdRagId = Shader.PropertyToID("_HS2TearRag");

    static string BdG(double x) => double.IsNaN(x) ? "NaN" : x.ToString("0.#####", CultureInfo.InvariantCulture);

    /// <summary>edgeBand as cloth.look reads it (NaN when the read fails).</summary>
    static double BdRead(Host h, string k, ClothGarmentKey key)
    {
        var r = h.Call(new { cmd = "cloth.look", key = k, part = key.Part, renderer = key.Renderer });
        var t = r.Value<bool?>("ok") == true ? r["values"]?[ClothValues.EdgeBand] : null;
        return t != null && t.Type != JTokenType.Null ? (double)t : double.NaN;
    }

    static ClothLookEntry BdEntry(Host h, string k, ClothGarmentKey key) => BlockOf(h, k).FindLook(key);

    static bool BdStored(Host h, string k, ClothGarmentKey key) => BdEntry(h, k, key)?.Values?.Has(ClothValues.EdgeBand) == true;

    static float BdActs(Host h, string k, ClothGarmentKey key) => ClothValues.Look(BdEntry(h, k, key)?.Values, key.Part, key.Renderer).EdgeBand;

    /// <summary>The marked materials of the garment's renderer and their distinct _HS2TearRag.w.</summary>
    static (int marked, float[] w) BdMaterials(Host h, string k, ClothGarmentKey key)
    {
        var smr = SmrOf(h, k, key);
        var w = new List<float>();
        int n = 0;
        if (smr)
            foreach (var m in smr.sharedMaterials)
            {
                if (!m || !m.shader) continue;
                var kw = m.shader.keywordSpace.FindKeyword(ClothLook.KeywordName);
                if (!kw.isValid || !m.IsKeywordEnabled(kw)) continue;
                n++;
                float x = m.GetVector(BdRagId).w;
                if (!w.Contains(x)) w.Add(x);
            }
        return (n, w.ToArray());
    }

    /// <summary>The garment's band everywhere it is held: cloth.look's read, the entry's member, the value as it acts, the row's values, the marked materials.</summary>
    static string BdText(Host h, string k, ClothGarmentKey key)
    {
        var e = BdEntry(h, k, key);
        var row = LookRow(h, k, key);
        var (n, w) = BdMaterials(h, k, key);
        return $"cloth.look edgeBand {BdG(BdRead(h, k, key))}; stored {(BdStored(h, k, key) ? e.Values.Get(ClothValues.EdgeBand).ToString(Formatting.None) : "no member")}; acts {BdG(BdActs(h, k, key))}; " +
               $"row {(row == null ? "none" : "band " + BdG(row.Values.EdgeBand) + ", mark " + row.Mark)}; marked materials {n}, _HS2TearRag.w {string.Join("/", w.Select(x => BdG(x)))}; " +
               $"entry values {(e == null ? "no entry" : e.Values.ToJObject().ToString(Formatting.None))}";
    }

    /// <summary>Band <paramref name="want"/> everywhere it is held (the materials only when the mark is declared and some are marked).</summary>
    static bool BdIs(Host h, string k, ClothGarmentKey key, float want, bool stored, bool declared)
    {
        var row = LookRow(h, k, key);
        var (n, w) = BdMaterials(h, k, key);
        return (float)BdRead(h, k, key) == want && BdStored(h, k, key) == stored && BdActs(h, k, key) == want && row != null && row.Values.EdgeBand == want &&
               (!declared || (n > 0 && w.All(x => x == want)));
    }

    static void LookH_F4_Band()
    {
        Group("QF9", "the edge band is 0 by default and in both presets (cloth.look, the entry, the row, the materials); control: a band set by the value is held and drawn", () =>
        {
            bool declared = MarkDeclared;
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) { Check("QF9" + vt + ": the top as cloth", false, "none"); continue; }
                    var run = FxDamage(h, k, key, 0.5f, out var r);
                    MendSettle(h, k, key);
                    bool present = r.Ok && run != null && run.ErrorCode == null && (Inst(h, k, key)?.TearOperations ?? 0) > 0 && LookRow(h, k, key) != null;
                    Check($"QF9{vt} defaults: cloth.look reads edgeBand 0, no edgeBand stored, the row's band 0, the marked materials' _HS2TearRag.w 0 (Present: operations > 0, a look row)",
                          present && BdIs(h, k, key, 0f, false, declared), $"operations {Inst(h, k, key)?.TearOperations}; {BdText(h, k, key)}");
                    foreach (var preset in new[] { ClothValues.PresetFine, ClothValues.PresetBold })
                    {
                        int e0 = Entries(h);
                        var p = h.Ops.UndressLookPreset(k, key.Part, key.Renderer, preset, FxUser);
                        MendSettle(h, k, key);
                        Check($"QF9{vt} «{preset}»: edgeBand 0 and no edgeBand stored",
                              p.Ok && BdIs(h, k, key, 0f, false, declared), $"{p.Status} {p.Code}; entries +{Entries(h) - e0} «{Top(h)}»; {BdText(h, k, key)}");
                    }
                    string why = FxSet(h, k, key, new JObject { [ClothValues.EdgeBand] = 0.015 });
                    Check($"QF9{vt} control: cloth.look's op with edgeBand 0.015 stores it; the row and the marked materials carry 0.015",
                          why == null && BdIs(h, k, key, 0.015f, true, declared), $"{why ?? "ok"}; {BdText(h, k, key)}");
                    // R2: a stored 0.004 (the 51ce8130 player's «Fine») and its two cures
                    why = FxSet(h, k, key, new JObject { [ClothValues.EdgeBand] = 0.004 });
                    string old = BdText(h, k, key);
                    bool oldOk = why == null && BdIs(h, k, key, 0.004f, true, declared);
                    var f2 = h.Ops.UndressLookPreset(k, key.Part, key.Renderer, ClothValues.PresetFine, FxUser);
                    MendSettle(h, k, key);
                    string cured = BdText(h, k, key);
                    bool curedOk = f2.Ok && BdIs(h, k, key, 0f, false, declared);
                    string why2 = FxSet(h, k, key, new JObject { [ClothValues.EdgeBand] = 0.004 });
                    string why3 = FxSet(h, k, key, new JObject { [ClothValues.EdgeBand] = 0.0 });
                    Check($"QF9{vt} R2: a stored 0.004 (the old «Fine») acts as 0.004; «Fine» pressed again takes it out; stored again, the value 0 takes it out",
                          oldOk && curedOk && why2 == null && why3 == null && BdIs(h, k, key, 0f, false, declared),
                          $"stored 0.004: {old}; «Fine» again ({f2.Status} {f2.Code}): {cured}; 0.004 then 0 ({why2 ?? "ok"}, {why3 ?? "ok"}): {BdText(h, k, key)}");
                }
                finally { h.Dispose(); }
            }
        });
        Group("QF9F", "F1's trial fixture (a «Quick tear» by the trial player, the look never touched) stores no edgeBand and acts with band 0", () =>
        {
            string path = FxFixture;
            if (!File.Exists(path)) { Warn("QF9F: development input absent: Cache/fixtures_f1/" + Path.GetFileName(path)); return; }
            JObject entry = null;
            using (var fs = File.OpenRead(path))
            using (var z = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                string json;
                using (var sr = new StreamReader(z.GetEntry("scene.json").Open(), Encoding.UTF8)) json = sr.ReadToEnd();
                entry = JObject.Parse(json).Descendants().OfType<JProperty>().Where(p => p.Name == "looks" && p.Value is JArray)
                    .SelectMany(p => (JArray)p.Value).OfType<JObject>().FirstOrDefault(e => (string)e["renderer"] == TopRenderer);
            }
            int fileHoles = (entry?["holes"] as JArray)?.Count ?? 0;
            bool fileBand = entry?["values"]?[ClothValues.EdgeBand] != null;
            Check("QF9F: the file's look entry of her top stores no edgeBand (control: the entry is there with small holes)", entry != null && fileHoles > 0 && !fileBand,
                  $"entry {(entry == null ? "none" : "values " + (entry["values"]?.ToString(Formatting.None) ?? "none") + ", holes " + fileHoles)}");
            var h = NewHost();
            try
            {
                h.Ok(new { cmd = "scene.load", path }, "scene.load " + Path.GetFileName(path));
                h.Frames(3);
                string k = OnlyChara(h);
                var w = k == null ? null : Worn(h, k, "clothes:top", TopRenderer);
                if (w == null) { Check("QF9F: her top is worn", false, "none"); return; }
                var key = w.Key;
                h.Ok(new { cmd = "chara.motion", key = k, physics = false, look = false }, "QF9F: physics and look off");
                h.Until(() => h.Part.Instance(k, key) != null && h.Part.Busy(k) == ClothBusy.None, 60);
                MendSettle(h, k, key);
                Check("QF9F: loaded, her top acts with edgeBand 0 (cloth.look, the row's band, the marked materials)", BdIs(h, k, key, 0f, false, MarkDeclared), BdText(h, k, key));
            }
            finally { h.Dispose(); }
        });
    }

    /// <summary>Look values by cloth.look's op (StudioOps.UndressLook; one entry «Tear look»); null or why not.</summary>
    static string FxSet(Host h, string k, ClothGarmentKey key, JObject values)
    {
        var r = h.Ops.UndressLook(k, key.Part, key.Renderer, values, null, FxUser);
        MendSettle(h, k, key);
        return r.Ok ? null : r.Code + " " + r.Message;
    }
}
