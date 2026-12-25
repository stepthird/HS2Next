// ChainTest, the hooks' effects (spec 10.5, 10.6): an Animator bind after the port wrote a swung skirt binds the start pose (IO7 = IJ6), a light DynBone
// flush after the hair swung re-takes rests equal to a fresh build's (IU6).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Motion.DynamicBones;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class ChainTest
{
    /// <summary>The character's transforms by their path of names under its root (holders skipped).</summary>
    static Dictionary<string, Transform> Paths(Transform root)
    {
        var d = new Dictionary<string, Transform>(StringComparer.Ordinal);
        void Walk(Transform t, string p)
        {
            if (!d.ContainsKey(p)) d[p] = t;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (SceneNodeHolder.IsHolder(c)) continue;
                Walk(c, p + "/" + c.name);
            }
        }
        Walk(root, root.name);
        return d;
    }

    static void Headless_D_Life()
    {
        Group("IO7", "an Animator bind after the port wrote a swung skirt binds the start pose: physics off, every chain bone equals a fresh build's", () =>
        {
            var h = NewHost();
            try
            {
                string ka = BrChan(h);
                string top = ClothPartKeys.Canonical("clothes:top");
                HairUse(h, ka, top);
                var ch = Inst(h, ka, top);
                if (ch == null) { Check("BR-Chan's top has a chain instance", false); return; }
                // the T-pose, swung by turns: the port writes the skirt bones (cf_J_Legsk_05_00 among them)
                double turned = 0;
                for (int f = 0; f < 20; f++)
                {
                    Place(h, ka, Vector3.zero, new Vector3(0f, (f % 10) * 9f, 0f));
                    h.Frames(1);
                }
                for (int k = 0; k < ch.BoneCount; k++)
                    if (ch.PortWritten(k)) turned = Math.Max(turned, Deg(ch.Bone(k).localRotation, ch.Chains[ch.ChainOf(k)].RestLocalRotation(ch.LocalIndex(k))));
                Place(h, ka, Vector3.zero, Vector3.zero);
                h.Ok(new { cmd = "chara.anime", key = ka, group = 19, category = 0, no = 0, speed = 1 }, "A: Idle_00 after the swing (the bind)");
                var b = h.Ok(new
                {
                    cmd = "batch",
                    cmds = new object[]
                    {
                        new Dictionary<string, object> { ["cmd"] = "chara.load", ["path"] = femaleRel, ["sex"] = "female", ["as"] = "b" },
                        new Dictionary<string, object> { ["cmd"] = "chara.anime", ["key"] = "$b.added.0.key", ["group"] = 19, ["category"] = 0, ["no"] = 0, ["speed"] = 1 },
                    },
                }, "B: a fresh build with Idle_00 before any frame");
                string kb = (string)b["results"]?[0]?["added"]?[0]?["key"];
                if (kb == null) { Check("B added", false, Short(h.LastText)); return; }
                h.Frames(30);
                foreach (var k in new[] { ka, kb })
                {
                    h.Ok(new { cmd = "chara.motion", key = k, paused = true, physics = false }, "paused, physics off");
                    h.Ok(new { cmd = "chara.anime", key = k, group = 19, category = 0, no = 0, time = 0.25 }, "Idle_00 at 0.25");
                }
                h.Frames(2);
                var ra = h.Rt.FindChara(ka); var rb = h.Rt.FindChara(kb);
                var pa = Paths(ra.Root.transform).ToDictionary(x => x.Value, x => x.Key.Substring(x.Key.IndexOf('/') + 1));
                var pb = Paths(rb.Root.transform).ToDictionary(x => x.Key.Substring(x.Key.IndexOf('/') + 1), x => x.Value);
                int n = 0, bad = 0;
                double maxAng = 0, maxPos = 0;
                var worst = new List<string>();
                foreach (var c in ra.Motion.Get<DynamicBoneStage>().Chains)
                    for (int i = 0; i < c.ParticleCount; i++)
                    {
                        var t = c.ParticleTransform(i);
                        if (!t || !pa.TryGetValue(t, out var p)) continue;
                        n++;
                        if (!pb.TryGetValue(p, out var u)) { bad++; worst.Add("missing in B: " + p); continue; }
                        double ang = Deg(t.localRotation, u.localRotation), dp = (t.localPosition - u.localPosition).magnitude;
                        maxAng = Math.Max(maxAng, ang); maxPos = Math.Max(maxPos, dp);
                        if (ang > 1e-4 || dp > 1e-6) { bad++; if (worst.Count < 6) worst.Add($"{t.name} {ang:G3} deg"); }
                    }
                Check($"every chain bone of A (the port turned the skirt {F(turned, 2)} > 1 degree before the bind) equals the fresh build B's (1e-6 / 1e-4 deg)",
                      n > 0 && bad == 0 && turned > 1, $"{n} bones, max {G(maxAng)} deg / {G(maxPos)}; {bad} over" + (worst.Count > 0 ? ": " + string.Join(", ", worst) : ""));
            }
            finally { h.Dispose(); }
        });

        Group("IU6", "a light DynBone flush after the hair swung: the instance re-takes rests equal to a fresh build's", () =>
        {
            var h = NewHost();
            try
            {
                string ka = BrChan(h);
                string hair = ClothPartKeys.Canonical("hair:back");
                HairUse(h, ka, hair);
                var ch = Inst(h, ka, hair);
                if (ch == null) { Check("BR-Chan's back hair has a chain instance", false); return; }
                Anime(h, ka, 19, 0, 0, 0f, 1f);
                for (int f = 0; f < 30; f++) { Place(h, ka, Vector3.zero, new Vector3(0f, (f % 10) * 8f, 0f)); h.Frames(1); }
                double swung = Swing(ch);
                int retakes = ch.Retakes;
                var r = h.Ok(new { cmd = "chara.edit.hairBundle", key = ka, part = "back", index = 0, move = new[] { 0.6, 0.6, 0.6 } }, "a hair bundle edit (a light flush)");
                h.Rt.ApplyNow();
                h.Frames(1);
                ch = Inst(h, ka, hair);
                // B: a fresh build with the same edit, no physics history
                string kb = BrChan(h);
                h.Ok(new { cmd = "chara.edit.hairBundle", key = kb, part = "back", index = 0, move = new[] { 0.6, 0.6, 0.6 } }, "B: the same edit");
                h.Rt.ApplyNow();
                var rb = h.Rt.FindChara(kb);
                var pb = Paths(rb.Root.transform).ToDictionary(x => x.Key.Substring(x.Key.IndexOf('/') + 1), x => x.Value);
                var ra = h.Rt.FindChara(ka);
                var pa = Paths(ra.Root.transform).ToDictionary(x => x.Value, x => x.Key.Substring(x.Key.IndexOf('/') + 1));
                var dbB = rb.Motion.Get<DynamicBoneStage>();
                int n = 0, bad = 0;
                double worst = 0;
                foreach (var c in ch?.Chains ?? new List<DynamicBoneChain>())
                    for (int i = 0; i < c.ParticleCount; i++)
                    {
                        var t = c.ParticleTransform(i);
                        if (!t || !pa.TryGetValue(t, out var p) || !pb.TryGetValue(p, out var u)) continue;
                        var cb = dbB.Chains.FirstOrDefault(x => x.Root && pa.TryGetValue(c.Root, out var rp) && pb.TryGetValue(rp, out var ru) && x.Root == ru);
                        if (cb == null || i >= cb.ParticleCount) continue;
                        n++;
                        double ang = Deg(c.RestLocalRotation(i), cb.RestLocalRotation(i));
                        worst = Math.Max(worst, ang);
                        if (ang > 1e-4 || (c.RestLocalPosition(i) - cb.RestLocalPosition(i)).magnitude > 1e-6) bad++;
                    }
                Check($"the flush re-took the chains ({(ch?.Retakes ?? 0) - retakes} re-takes) and every rest equals the fresh build's (present: the hair had swung {F(swung)} > 0.05; dynBone {(string)r["dynBone"] ?? "?"})",
                      ch != null && n > 0 && bad == 0 && swung > 0.05 && ch.Retakes > retakes, $"{n} particles, worst {G(worst)} deg, {bad} over");
            }
            finally { h.Dispose(); }
        });
    }
}
