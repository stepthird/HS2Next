// ClothTest: what self-collision and layers cost in a settle (EW5, EW6: named measurements, reported; the lead sets bars). BR-Chan's top, 60 steps each, the
// Editor's Burst code under whatever load the machine carries (printed).
using System;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class ClothTest
{
    static void Headless_I_Cost()
    {
        if (!(Want("EW5") || Want("EW6"))) return;
        var h = NewHost();
        ClothPart.SettleFrameMs = 200;
        try
        {
            string br = BrChan(h);
            Idle(h, br);
            var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
            if (top == null) return;
            double StepMs(string self)
            {
                Edit(h, br, b => { var e = b.Find(top.Value); ClothEdits.Reset(e); return ClothEdits.SetValues(e, new JObject { [ClothValues.SelfCollision] = self }, out _); });
                var run = SettleNow(h, br, new[] { top.Value }, 60, ExecuteOptions.NotRecorded);
                var r = run.Results.FirstOrDefault(x => x.Key.Equals(top.Value));
                return r == null || r.Steps == 0 ? double.NaN : r.Ms / r.Steps;
            }
            Group("EW5", "self-collision's share of a settle step on BR-Chan's top (measured)", () =>
            {
                Info(Load());
                double off = StepMs(ClothValues.SelfOff), on = StepMs(ClothValues.SelfOn);
                Measure($"EW5 BR-Chan's top, 60 settle steps: {F(off, 2)} ms a step without self-collision, {F(on, 2)} ms with it: its share {F(100.0 * (on - off) / Math.Max(1e-9, on), 1)} %");
                Check("both settles ran", !double.IsNaN(off) && !double.IsNaN(on), $"{F(off, 2)} / {F(on, 2)}");
                Edit(h, br, b => ClothEdits.SetValues(b.Find(top.Value), new JObject { [ClothValues.Thickness] = 0.03 }, out _));
                var gx = Inst(h, br, top.Value)?.Sim?.Graph;
                Check("EW5: the rest-proximity exclusion is 1.5 x the part's thickness (thickness 0.03 -> 0.045)", gx != null && Mathf.Abs(gx.SelfExcludeDistance - 0.045f) < 1e-6f, gx == null ? "no graph" : F(gx.SelfExcludeDistance, 4));
                Edit(h, br, b => { var e = b.Find(top.Value); return ClothEdits.SetValues(e, new JObject { [ClothValues.SelfCollision] = null, [ClothValues.Thickness] = null }, out _); });
            });
            Group("EW6", "the layers' share of a settle step: BR-Chan's top over her inner top (measured)", () =>
            {
                var inner = Worn(h, br, "clothes:innerTop");
                if (inner == null) { Info("BR-Chan wears no inner top: EW6 not measured on her"); Check("EW6 measured (an inner top is worn)", false, "no clothes:innerTop renderer"); return; }
                double alone = StepMs(ClothValues.SelfOff);
                var key = Use(h, br, "clothes:innerTop", ClothPartEntry.ModeStill);
                double over = StepMs(ClothValues.SelfOff);
                var i = Inst(h, br, top.Value);
                Measure($"EW6 BR-Chan's top (layer {i?.Layer}) over her inner top {key?.Renderer} (layer {Inst(h, br, key ?? default)?.Layer}): {F(alone, 2)} ms a step alone, {F(over, 2)} ms over the inner top: the layers' share {F(100.0 * (over - alone) / Math.Max(1e-9, over), 1)} %");
                Check("both settles ran", !double.IsNaN(alone) && !double.IsNaN(over), $"{F(alone, 2)} / {F(over, 2)}");
            });
        }
        finally { h.Dispose(); }
    }
}
