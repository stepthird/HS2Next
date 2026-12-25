// SceneRuntimeTest R14 (7.4a package R): the look through save -> load -> save -> load
// -> save with the clock running. BR-Chan alone on the idle row standing still (speed 0), the view camera of the standard parts as the look's target,
// 120 ticks of 1/60, file 1; each load is followed by one tick (the load's own frame: a loaded scene runs, R20) before the next save.
//   eyes NO_LOOK, neck FIX   the stored values are what the stages show: files 1, 2 and 3 byte-equal; at each save the motion had advanced,
//                            so the capture read the stages (it counts only the values it changed)
//   eyes FORWARD, neck ANIMATION (the defaults; control)   the eye look restarts its smoothing at the build (as HS2's LoadAngle): files 1 and 2 differ
//                            in the eye rotations only (one jump), files 2 and 3 are byte-equal
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;

public static partial class SceneRuntimeTest
{
    static void R14(RuntimeServices services)
    {
        Section("R14", "the look through save -> load -> save with the clock running");
        var t = TestTargets.Load();
        string female = TestTargets.Abs(t.visual.female);
        foreach (var (held, label) in new[] { (true, "eyes NO_LOOK, neck FIX"), (false, "eyes FORWARD, neck ANIMATION (control)") })
        {
            byte[] f1, f2, f3;
            int w1, w2, w3;
            bool m1, m2, m3;
            var s = NewSession(services, 0x1414UL);
            var rt = new SceneRuntime(s, services, null, false).AddStandardParts();
            try
            {
                var add = rt.Ops.AddCharaFromCard(female);
                bool added = add != null && add.Ok;
                Check(label + ": add BR-Chan", added, add?.ToString());
                if (!added) continue;
                string id = add.NewId;
                bool ok = s.SetAnimation(id, Fixture.Idle).Ok & s.Set(id, "chara.anime.speed", 0f).Ok;
                if (held) ok &= s.Set(id, "chara.look.eyes", 3).Ok & s.Set(id, "chara.look.neck", 4).Ok;
                Check(label + ": the row standing still and the look patterns", ok);
                if (!ok) continue;
                rt.Apply();
                for (int i = 0; i < 120; i++) rt.Tick(1f / 60f);
                f1 = R14Save(rt, out w1, out m1);
            }
            finally { rt.Dispose(); }
            using (var x = new LoadedScene(services, f1))
            {
                Check(label + ": load file 1", x.Load.Ok, x.Load.ToString());
                if (!x.Load.Ok) continue;
                x.Runtime.Tick(1f / 60f);
                f2 = R14Save(x.Runtime, out w2, out m2);
            }
            using (var y = new LoadedScene(services, f2))
            {
                Check(label + ": load file 2", y.Load.Ok, y.Load.ToString());
                if (!y.Load.Ok) continue;
                y.Runtime.Tick(1f / 60f);
                f3 = R14Save(y.Runtime, out w3, out m3);
            }
            var a12 = R14LinesApart(f1, f2);
            var a23 = R14LinesApart(f2, f3);
            string seen = $"motion advanced before each save {m1}, {m2}, {m3}; values the capture changed {w1}, {w2}, {w3}; scene.json lines apart 1-2: {(a12.Count == 0 ? "none" : string.Join(", ", a12))}; 2-3: {(a23.Count == 0 ? "none" : string.Join(", ", a23))}";
            Check(label + ": Present: the motion advanced before each save, so the capture read the look", m1 && m2 && m3, seen);
            if (held)
                Check(label + ": files 1, 2 and 3 byte-equal", Same(f1, f2) && Same(f2, f3), seen + "; " + Diff(f1, f2));
            else
            {
                Check(label + ": files 1 and 2 differ in the eye rotations only", a12.Count > 0 && a12.All(p => p.StartsWith("nodes/chara/look/eyeRotations", StringComparison.Ordinal)), seen);
                Check(label + ": files 2 and 3 byte-equal", Same(f2, f3), seen + "; " + Diff(f2, f3));
            }
        }
    }

    /// <summary>The scene's bytes (the capture first), the number of values the capture changed, and whether every character's motion had advanced.</summary>
    static byte[] R14Save(SceneRuntime rt, out int writes, out bool advanced)
    {
        advanced = rt.Charas().All(c => c.MotionAdvanced);
        int w0 = rt.Capture.TotalWrites;
        var b = rt.Ops.ToBytes(FixedSave());
        writes = rt.Capture.TotalWrites - w0;
        return b;
    }

    /// <summary>The key paths of the scene.json lines that differ between two files (same line count assumed; a different count is one entry).</summary>
    static List<string> R14LinesApart(byte[] a, byte[] b)
    {
        string[] x = R14SceneJson(a).Split('\n'), y = R14SceneJson(b).Split('\n');
        var off = new List<string>();
        if (x.Length != y.Length) off.Add($"{x.Length} lines against {y.Length}");
        for (int i = 0; i < Math.Min(x.Length, y.Length); i++)
        {
            if (x[i] == y[i]) continue;
            var keys = new List<string>();
            int indent = int.MaxValue;
            for (int j = i; j >= 0; j--)
            {
                string tl = x[j].TrimStart();
                int n = x[j].Length - tl.Length;
                if (n >= indent) continue;
                indent = n;
                int colon = tl.IndexOf("\":", StringComparison.Ordinal);
                if (tl.StartsWith("\"") && colon > 0) keys.Insert(0, tl.Substring(1, colon - 1));
            }
            off.Add(string.Join("/", keys));
        }
        return off.Distinct().ToList();
    }

    static string R14SceneJson(byte[] container)
    {
        using (var z = new ZipArchive(new MemoryStream(container), ZipArchiveMode.Read))
        using (var s = z.GetEntry("scene.json").Open())
        using (var m = new MemoryStream())
        {
            s.CopyTo(m);
            return Encoding.UTF8.GetString(m.ToArray());
        }
    }
}
