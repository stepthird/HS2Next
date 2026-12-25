// SceneRuntimeTest R15 (7.4a package H): SceneOps around the capture. BR-Chan on the idle row,
// 30 ticks of 1/60 before each part, so the capture has values to write.
//   save      one Ops.ToBytes: the capture runs once (Capture.LastWrites = the values that save wrote, > 0; a second pass used to
//             reset it to 0); a handler subscribed after the runtime sees Changed(Capture), Saving, Saved, once each and in that
//             order; two runtimes that load that save and run the same ticks save the same bytes, one through SceneOps, one
//             captured by hand first (the order of 1.4); hashes printed
//   refused   Delete and Duplicate of [the character, a missing id] and of no id (30 ticks before each) answer their error and leave
//             the scene as it was:
//             the version, the dirty mark, the capture's count and the Capture batches unchanged; a valid duplicate still
//             captures first (control, after 30 more ticks), then undo
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;

public static partial class SceneRuntimeTest
{
    static void R15(RuntimeServices services)
    {
        Section("R15", "SceneOps: one capture per save; a refused delete or duplicate changes nothing");
        string female = TestTargets.Abs(TestTargets.Load().visual.female);
        byte[] viaOps = null, byHand = null;

        // save through SceneOps, with the events a later handler sees
        var s = NewSession(services, 0x1515UL);
        var rt = new SceneRuntime(s, services, null, false).AddStandardParts();
        try
        {
            string id = R15Character(s, rt, female, "save");
            if (id == null) return;
            var seen = new List<string>();
            s.Events.Changed += b => { if (b.Origin == ChangeOrigin.Capture) seen.Add("Changed(Capture)"); };
            s.Events.Saving += () => seen.Add("Saving");
            s.Events.Saved += r => seen.Add("Saved");
            bool advanced = rt.Charas().All(c => c.MotionAdvanced);
            int w0 = rt.Capture.TotalWrites;
            viaOps = rt.Ops.ToBytes(FixedSave());
            int wrote = rt.Capture.TotalWrites - w0, last = rt.Capture.LastWrites;
            Check("save: Present: the motion advanced, the save captured values", advanced && wrote > 0, $"advanced {advanced}, values written {wrote}");
            Check("save: one capture: Capture.LastWrites = the values the save wrote", last == wrote && wrote > 0, $"LastWrites {last}, written {wrote}");
            Check("save: a handler after the runtime sees Changed(Capture), Saving, Saved once each, in that order",
                seen.SequenceEqual(new[] { "Changed(Capture)", "Saving", "Saved" }), string.Join(", ", seen));

            // refused delete / duplicate: nothing changes (30 ticks before each, so a capture would write)
            int batches = 0;
            s.Events.Changed += b => { if (b.Origin == ChangeOrigin.Capture) batches++; };
            foreach (var (what, run, code) in new (string, Func<CommandResult>, string)[]
            {
                ("delete [character, missing]", () => rt.Ops.Delete(new[] { id, "0000000000000000000000000000dead" }), CommandCodes.NotFound),
                ("duplicate [character, missing]", () => rt.Ops.Duplicate(new[] { id, "0000000000000000000000000000dead" }), CommandCodes.NotFound),
                ("delete of no id", () => rt.Ops.Delete(new string[0]), CommandCodes.BadArgs),
                ("duplicate of no id", () => rt.Ops.Duplicate(new string[0]), CommandCodes.BadArgs),
            })
            {
                for (int i = 0; i < 30; i++) rt.Tick(1f / 60f);
                Check("refused " + what + ": Present: the motion advanced", rt.Charas().All(c => c.MotionAdvanced));
                long v0 = s.Commands.Version;
                bool dirty0 = s.Commands.IsDirty;
                int t0 = rt.Capture.TotalWrites, b0 = batches;
                var r = run();
                Check("refused " + what + ": " + code + ", the version, the dirty mark, the capture's count and the Capture batches unchanged",
                    r.Status == CommandStatus.Error && r.Code == code && s.Commands.Version == v0 && s.Commands.IsDirty == dirty0 && rt.Capture.TotalWrites == t0 && batches == b0,
                    $"{r}; version {v0} -> {s.Commands.Version}, dirty {dirty0} -> {s.Commands.IsDirty}, writes {t0} -> {rt.Capture.TotalWrites}, batches {b0} -> {batches}");
            }
            for (int i = 0; i < 30; i++) rt.Tick(1f / 60f);
            int t1 = rt.Capture.TotalWrites, b1 = batches;
            var dup = rt.Ops.Duplicate(new[] { id });
            Check("control: a valid duplicate captures first", dup.Ok && rt.Capture.TotalWrites > t1 && batches == b1 + 1, $"{dup}; writes {t1} -> {rt.Capture.TotalWrites}, batches {b1} -> {batches}");
            if (dup.Ok) { s.Commands.Undo(); rt.Apply(); }
        }
        finally { rt.Dispose(); }

        // identical bytes: two runtimes load the same file and run the same 30 ticks; one saves through SceneOps, the other
        // captures by hand first (the order of 1.4). (Two runtimes that each import the card differ in the import's time.)
        if (viaOps == null) return;
        byte[] throughOps = null;
        using (var x = new LoadedScene(services, viaOps))
        {
            Check("bytes: load the save (SceneOps side)", x.Load.Ok, x.Load.ToString());
            if (!x.Load.Ok) return;
            for (int i = 0; i < 30; i++) x.Runtime.Tick(1f / 60f);
            throughOps = x.Runtime.Ops.ToBytes(FixedSave());
        }
        using (var y = new LoadedScene(services, viaOps))
        {
            Check("bytes: load the save (by-hand side)", y.Load.Ok, y.Load.ToString());
            if (!y.Load.Ok) return;
            for (int i = 0; i < 30; i++) y.Runtime.Tick(1f / 60f);
            y.Runtime.ApplyNow();
            y.Runtime.Capture.CaptureAll();
            byHand = y.Runtime.Ops.ToBytes(FixedSave());
        }
        string Hash(byte[] b)
        {
            if (b == null) return "null";
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "").Substring(0, 16);
        }
        Info($"R15 bytes through SceneOps {throughOps?.Length} sha256 {Hash(throughOps)}; captured by hand {byHand?.Length} sha256 {Hash(byHand)}; the loaded file {Hash(viaOps)}");
        Check("bytes: Present: the 30 ticks changed what the capture writes (not the loaded file's bytes)", throughOps != null && !Same(throughOps, viaOps));
        Check("bytes: the save through SceneOps equals the save captured by hand first", Same(throughOps, byHand),
            throughOps == null || byHand == null ? "null" : "scene.json lines apart: " + string.Join(", ", R14LinesApart(throughOps, byHand)));
    }

    /// <summary>BR-Chan added on the idle row, applied, 30 ticks of 1/60; its id, or null (a failed check) when the add fails.</summary>
    static string R15Character(SceneSession s, SceneRuntime rt, string card, string label)
    {
        var add = rt.Ops.AddCharaFromCard(card);
        bool ok = add != null && add.Ok && s.SetAnimation(add.NewId, Fixture.Idle).Ok;
        Check(label + ": BR-Chan added on the idle row", ok, add?.ToString());
        if (!ok) return null;
        rt.Apply();
        for (int i = 0; i < 30; i++) rt.Tick(1f / 60f);
        return add.NewId;
    }
}
