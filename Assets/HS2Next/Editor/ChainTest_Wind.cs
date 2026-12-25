// ChainTest, the body before its field (IC7), the wind (IW3, IW4, IW6) and repeatability by scene.step (IR1, IR3) (spec 8.1, 9, 14).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using Unity.Mathematics;
using UnityEngine;

public static partial class ChainTest
{
    const string SaveClock = "2026-11-17T00:00:00Z";

    /// <summary>The scene's wind set as the scene block's edit (hair.wind's effect; no history), applied at once.</summary>
    static void SetWind(Host h, object values)
    {
        var w = h.Rt.Model.Cloth != null ? SceneClothWorld.Parse(h.Rt.Model.Cloth.ToJson()) : new SceneClothWorld();
        string why = ClothValues.SetWind(w, JObject.FromObject(values), out _);
        if (why != null) { Check("the wind's values", false, why); return; }
        var r = h.Session.Commands.Execute(new ClothWorldEditCommand(w), ExecuteOptions.NotRecorded);
        if (!r.Ok) Check("the wind's edit", false, r.Code + ": " + r.Message);
        h.Rt.ApplyNow();
    }

    /// <summary>Per strand the root-to-tip direction of the particles (the calm pose's, to compare with).</summary>
    static List<Vector3> TipDirs(ChainInstance ch)
    {
        var l = new List<Vector3>();
        foreach (var s in ch.Strands)
        {
            int tip = s.Particles[s.Particles.Length - 1];
            int root = s.Particles[0];
            while (ch.ParentOf(root) >= 0) root = ch.ParentOf(root);
            l.Add((Vector3)(ch.State.X[tip] - ch.State.A[root]));
        }
        return l;
    }

    /// <summary>The median over strands of the angle (degrees) between the tips' directions now and in the calm pose (IB4's form: the wind's tilt).</summary>
    static double MedianTipAngle(ChainInstance ch, List<Vector3> calm)
    {
        var now = TipDirs(ch);
        var l = new List<double>();
        for (int i = 0; i < Math.Min(now.Count, calm.Count); i++)
        {
            if (now[i].sqrMagnitude < 1e-12f || calm[i].sqrMagnitude < 1e-12f) continue;
            double c = Math.Max(-1, Math.Min(1, Vector3.Dot(now[i].normalized, calm[i].normalized)));
            l.Add(Math.Acos(c) * 180 / Math.PI);
        }
        if (l.Count == 0) return double.NaN;
        l.Sort();
        return l[l.Count / 2];
    }

    static void Headless_E_Wind()
    {
        var h = NewHost();
        try
        {
            var br = BrChan(h);
            Idle(h, br);
            string hair = ClothPartKeys.Canonical("hair:back");
            var cc = (ClothChara)null;
            ChainInstance ch = null;
            Group("IC7", "before the skinned body's first bake: the fitted shapes (body fitted, a bake running); the bake completes later (body field)", () =>
            {
                HairUse(h, br, hair);
                h.Frames(1);
                cc = Chara(h, br);
                ch = Inst(h, br, hair);
                string first = cc?.ChainBody;
                bool baking = cc != null && cc.ChainFieldBaking;
                // wait by real time for the bake (cap 120 s)
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (cc != null && cc.ChainBody != "field" && sw.Elapsed.TotalSeconds < 120) { h.Frames(1); System.Threading.Thread.Sleep(1); }
                Check($"at the first frame: body {first}, a bake running {baking}; then body {cc?.ChainBody} after {F(sw.Elapsed.TotalSeconds, 2)} s ({cc?.SkinnedBakes} bakes)",
                      first == "fitted" && baking && cc.ChainBody == "field", "");
            });
            if (ch == null) { Check("the back hair's chain instance", false); return; }

            Group("IW3", "BR-Chan's back hair in a 3 m/s side wind, K 15: the median tip angle 12-30 degrees; speed 0: under 0.5", () =>
            {
                h.Frames(120);
                var dirs = TipDirs(ch);
                h.Frames(30);
                double calm = MedianTipAngle(ch, dirs);
                SetWind(h, new { speed = 30f, yaw = 90f, gust = 0f, turbulence = 0f });
                h.Frames(120);
                double windy = MedianTipAngle(ch, dirs);
                SetWind(h, new { speed = 0f, yaw = (float?)null, gust = (float?)null, turbulence = (float?)null });
                h.Frames(180);
                double back = MedianTipAngle(ch, dirs);
                Check($"the median tip angle in the wind {F(windy, 1)} deg in 12-30; calm {F(calm, 2)} and after {F(back, 2)} under 0.5 (present: {ch.Strands.Count} strands)",
                      windy >= 12 && windy <= 30 && calm < 0.5 && ch.Strands.Count > 0, "the angle 3 s after the wind stopped is printed, not judged");
            });

            Group("IW4", "a WindZone of the scene joins only with map on", () =>
            {
                var go = new GameObject("ChainTest wind zone");
                try
                {
                    var z = go.AddComponent<WindZone>();
                    z.mode = WindZoneMode.Directional;
                    z.windMain = 3f;
                    z.windTurbulence = 0f;
                    go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                    h.Frames(120);
                    var dirs = TipDirs(ch);
                    h.Frames(60);
                    double off = MedianTipAngle(ch, dirs);
                    SetWind(h, new { map = true });
                    h.Frames(180);
                    double on = MedianTipAngle(ch, dirs);
                    SetWind(h, new { map = (bool?)null });
                    h.Frames(120);
                    Check($"map off: {F(off, 2)} deg (under 0.5); map on: {F(on, 1)} deg (over 5) (present: the zone's windMain {z.windMain} > 0)", off < 0.5 && on > 5 && z.windMain > 0, "");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            });

            Group("IW6", "a pause holds the wind's time and the chain; scene.step advances both", () =>
            {
                SetWind(h, new { speed = 30f, yaw = 90f, gust = 1f, turbulence = 0.5f });
                h.Frames(30);
                h.Ok(new { cmd = "scene.pause", paused = true }, "pause");
                h.Frames(1);
                double t0 = h.Rt.Clock.Time;
                var x0 = ch.State.X.ToArray();
                h.Frames(30);
                double t1 = h.Rt.Clock.Time;
                bool held = ch.State.X.ToArray().SequenceEqual(x0);
                h.Ok(new { cmd = "scene.step", n = 10 }, "scene.step 10");
                double t2 = h.Rt.Clock.Time;
                double moved = 0;
                for (int i = 0; i < x0.Length; i++) moved = Math.Max(moved, math.distance(x0[i], ch.State.X[i]));
                h.Ok(new { cmd = "scene.pause", paused = false }, "resume");
                SetWind(h, new { speed = 0f, yaw = (float?)null, gust = (float?)null, turbulence = (float?)null });
                Check($"paused: the time {G(t0)} -> {G(t1)} and the particles held; scene.step 10: the time +{F(t2 - t1, 4)} s, the chain moved {F(moved)} > 0", t1 == t0 && held && t2 > t1 && moved > 0, "");
            });
        }
        finally { h.Dispose(); }

        // IR1 / IR3: one process, the same state and steps give equal bits, without and with wind
        foreach (bool windy in new[] { false, true })
        {
            Group(windy ? "IR3" : "IR1", windy ? "the wind under scene.step: two runs from the same state, equal bits" : "600 steps by scene.step twice from the same state: equal particles and bone writes", () =>
            {
                var hr = NewHost();
                try
                {
                    var k = ChainRich(hr);
                    hr.Ok(new { cmd = "chara.motion", key = k, look = false }, "look off");
                    AllUnder(hr, k);
                    if (windy) SetWind(hr, new { speed = 30f, yaw = 90f, gust = 0.5f, turbulence = 0.5f });
                    Anime(hr, k, 11, 5, 0, 0f, 1f);
                    string path = (string)hr.Ok(new { cmd = "scene.save", name = windy ? "ir3" : "ir1", overwrite = true, thumb = "placeholder", clock = SaveClock }, "save")["path"];
                    (List<float3> x, List<Quaternion> rot, double moved) RunOnce()
                    {
                        hr.Ok(new { cmd = "scene.load", path }, "load");
                        hr.Rt.ApplyNow();
                        string key = hr.Rt.Model.PreOrder().Select(n => n.Id).FirstOrDefault(id => hr.Rt.FindChara(id) != null);
                        hr.Ok(new { cmd = "chara.motion", key, look = false }, "look off");
                        hr.Ok(new { cmd = "scene.pause", paused = true }, "pause");
                        hr.Ok(new { cmd = "scene.step", n = 600 }, "scene.step 600");
                        var l = Chara(hr, key)?.Chains ?? new List<ChainInstance>();
                        var x = new List<float3>(); var rot = new List<Quaternion>();
                        double mv = 0;
                        foreach (var c in l)
                        {
                            for (int i = 0; i < c.State.Count; i++) { x.Add(c.State.X[i]); mv = Math.Max(mv, math.distance(c.State.X[i], c.State.A[i])); }
                            for (int b = 0; b < c.BoneCount; b++) rot.Add(c.Bone(b) ? c.Bone(b).localRotation : Quaternion.identity);
                        }
                        hr.Ok(new { cmd = "scene.pause", paused = false }, "resume");
                        return (x, rot, mv);
                    }
                    var a = RunOnce();
                    var b2 = RunOnce();
                    bool same = a.x.Count == b2.x.Count && a.x.Count > 0 && a.x.Zip(b2.x, (p, q) => p.Equals(q)).All(t => t)
                                && a.rot.Count == b2.rot.Count && a.rot.Zip(b2.rot, (p, q) => SameBits(p, q)).All(t => t);
                    Check($"two runs of 600 steps: equal bits of {a.x.Count} particles and {a.rot.Count} bone rotations (present: the chains move {F(a.moved)} > 0.05 from their animated places)",
                          same && a.moved > 0.05, "");
                }
                finally { hr.Dispose(); }
            });
        }
    }
}
