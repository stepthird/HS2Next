// The size rule of timed commands measured once per compile (7.4a): TimelineCompiler hands the canonical size that
// TimelineEvent.Problem measured to the compile, which applies the rule to that number; an input built by hand is measured
// by the compile as before. Same runs either way; an over-size event stays refused through the compiler.
using System;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes.Timeline;
using Newtonsoft.Json.Linq;

namespace HS2Next.Scenes.Tests
{
    using HS2Next.Save.Tests;

    public static class SceneTests_TimelineSize74a
    {
        static string Hex(int n) => n.ToString("x32");

        static string Runs(CompiledTimeline c) =>
            string.Join("\n", c.Runs.Select(r => r.Index + "|" + r.Id + "|" + r.T.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + r.RequestJson));

        public static void Run(TestRunner t)
        {
            const int n = 50;
            var doc = new TimelineDocument { Duration = 30 };
            for (int i = 0; i < n; i++)
                doc.Events.Add(new TimelineEvent(Hex(0x7a000 + i), (n - i) * 0.5f, JObject.Parse("{\"cmd\":\"chara.face\",\"key\":\"" + Hex(1000 + i % 3) + "\",\"eyes\":" + (i % 9) + "}")));
            // an over-size request (its canonical text is over 64 KiB), a disabled event and a request the rules refuse
            var big = new TimelineEvent(Hex(0x7b000), 1f, new JObject { ["cmd"] = "chara.face", ["pad"] = new string('x', TimelineLimits.MaxDoBytes) });
            doc.Events.Add(big);
            doc.Events.Add(new TimelineEvent(Hex(0x7b001), 2f, JObject.Parse("{\"cmd\":\"chara.face\"}")) { Enabled = false });
            doc.Events.Add(new TimelineEvent(Hex(0x7b002), 3f, JObject.Parse("{\"cmd\":\"timeline.set\"}")));
            t.Check(big.DoBytes > TimelineLimits.MaxDoBytes, "TS1: Present: the big request is over the limit (" + big.DoBytes + " bytes)");

            long m0 = TimelineEventRules.SizeMeasures;
            var c = TimelineCompiler.Compile(doc);
            long viaCompiler = TimelineEventRules.SizeMeasures - m0;
            var hand = doc.Events.Select(e => new TimelineEventInput { Id = e.Id, T = e.T, Enabled = e.Enabled, Do = e.Do }).ToList();
            long m1 = TimelineEventRules.SizeMeasures;
            var h = new CompiledTimeline(c.Duration, c.Loop, c.Autoplay, null, hand);
            long viaHand = TimelineEventRules.SizeMeasures - m1;
            t.Equal(0L, viaCompiler, "TS1: a compile of a document measures no request again (" + (n + 3) + " events)");
            t.Equal((long)(n + 1), viaHand, "TS1: inputs built by hand: the compile measures every enabled request the other rules let pass (" + (n + 1) + ")");
            t.Check(c.Runs.Count == n && Runs(c) == Runs(h), "TS1: the runs of both are the same (index, id, time, request text), " + n + " of them");
            t.Check(!c.Runs.Any(r => r.Id == big.Id) && !h.Runs.Any(r => r.Id == big.Id), "TS1: the over-size event is refused through the compiler and by hand");
            t.Check(c.Runs.Select(r => r.T).SequenceEqual(c.Runs.Select(r => r.T).OrderBy(x => x)), "TS1: in firing order");

            // a size given with an input is the one the rule reads
            var small = JObject.Parse("{\"cmd\":\"chara.face\"}");
            var given = new CompiledTimeline(10, false, false, null, new[]
            {
                new TimelineEventInput { Id = Hex(0x7c000), T = 1f, Do = small, CanonicalBytes = TimelineLimits.MaxDoBytes + 1 },
                new TimelineEventInput { Id = Hex(0x7c001), T = 2f, Do = small, CanonicalBytes = TimelineLimits.MaxDoBytes },
            });
            t.Check(given.Runs.Count == 1 && given.Runs[0].Id == Hex(0x7c001), "TS1: a given size over the limit is refused, one at the limit runs");
            t.Equal(null, TimelineEventRules.Problem(small, 20), "TS1: Problem with a size: the other rules still apply (a valid request passes)");
            t.Check(TimelineEventRules.Problem(JObject.Parse("{\"cmd\":\"timeline.set\"}"), 20) != null && TimelineEventRules.Problem(new JArray(), 20) != null,
                "TS1: Problem with a size still refuses a Timeline edit and a non-object");
        }
    }
}
