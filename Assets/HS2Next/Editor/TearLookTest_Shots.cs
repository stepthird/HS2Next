// TearLookTest.render, R2's parts (stage 2, shot holes, 15.3, 17.2, 17.3): graphics edit mode, because SkinnedMeshRenderer.BakeMesh skins
// only with a graphics device and a shot's garment ray reads the posed garment. Images in memory only, judged by numbers. Every group runs in both variants (the
// top used as cloth at the origin; the panel's «Make cloth» of the top with the root at (0, 10, 0)); the other garments are not cloth, so a shot meets both kinds.
// The crossings a check expects are computed here on their own: each shown clothes renderer baked, the bullet's line against every triangle in double, the hit's
// barycentric point on the rest positions (an untorn instance's source mesh, else the renderer's own mesh before its first hole).
//   QG1  fx.shoot through BR-Chan's chest with no ragdoll: holes on exactly the garments the line crosses (names printed), centres within 0.01 of the crossing
//        in rest space; the reply as 6.7's (hits, muzzle, target) with the end at the free tracer's (the end with no world)
//   QG2  with a ragdoll world: holes on the crossings of [muzzle, end], exit holes included, none beyond the end (present: bodies hit >= 1)
//   QG3  a shot while Idle plays: the holes in that frame, their rest centres the same bits over 60 frames, the drawn cut set centred on the hole's place now
//        (also after the root moved 1 unit; control: a camera on the old place sees it off centre)
//   QG4  studio.shotHoles off: no hole, no shared read, no shot-hole part; on: holes (present)
//   QG5  the 65th hole: the two nearest of 64 merge into their bounding sphere (this file's own arithmetic), the new hole made, cloth.holes.merged once
//   QG6  a cloth and a non-cloth garment both take holes (the instance's copy, a look copy), both marked
//   QG7  an unreadable mesh: no hole, the refusal (cloth.look.unreadable, once)
//   QG8  ten shots in 0.5 s on rows made before: exactly one reveal, no coverage computed while the shots come, the reveal between cloth.lookRefreshMs and
//        RefreshMs + 100 ms after the last hit (present: ten shots made holes, the reveal computed the coverage); restated for the coalesced reveal (R2b)
//   QG8b shots every 100 ms for 1.5 s on rows made before: exactly two reveals, the first while the shots come at the one-second leg (4 x RefreshMs + 0..100 ms
//        after the first hit), the second RefreshMs + 0..100 ms after the last hit; no coverage outside their frames (present: >= 16 holes, both reveals computed it)
//   QG8m a 3-second burst paced at 60 frames a second through her chest that passes 64 holes on a renderer: every reveal due by the shot rule (a merge made by a
//        shot is a shot's change: none at once on a hit's frame after the cap), at most 4 while the shots come, exactly one after the last hit
//   QG9  shot holes are saved (bits after a save and a load) and removed by «Mend all tears»
//   QU4  a shot's hole makes no history entry and is saved
//   QB4  a non-cloth garment with shot holes baked: the item's renderer record holds them
//   QG10 a 3-second burst at 20 shots a second on a running ragdoll: one skinned read a renderer a frame (counted), no frame's garment rays over cloth.shotRayMs
//        plus its longest test, every crossing's hole made, the late ones one frame after their shot (present: holes >= 30); QW10's Editor print in the plain
//        variant: the frames' p50 / p95 / max with the option on against off in three alternated pairs, the CPU load beside each pair (report only)
//   QW5  a single shot's garment ray on one character (the Editor's print, report only; the bar is T's on the player)
//   QW10p (report only, opt-in by -only QW10p; the lead's rulings of 20:05 and 20:1x) the cost of a hit by parts on the committed code: frames stepped phase by phase (AppCore.Frame's
//        edit-mode order) with the cloth part's Apply (the look following the block: rows, look copies, channel 6, marks, hole textures) and the reveal
//        (ClothChara.RefreshCoverage) timed apart; (a) the first hit on the garments, (b) a later hit, the option off as control, 7 alternated rounds; the unit
//        costs alone (a look copy, the marks, a hole texture); a 3-second burst stepped the same way: the frames that carry each part, three alternated pairs.
//        R2b (after 322e86fe, where a shot's reveal waits for RefreshMs of quiet or 4 x RefreshMs and comes due in the cloth part's LateApply): the LateApply is
//        stepped part by part and the cloth part's share is the reveal in a frame whose look counted one; each hit is followed until its own reveal; the burst is
//        paced at 60 frames a second of the wall clock with a tail of RefreshMs + 300 ms, and prints each part's frames over 1 ms and every reveal frame
//   QGL  the light path (the lead's ruling of 20:4x): (a) a burst's block equals S's Ensure + AddHole applied in the same order to a copy of the block
//        before (the command path's arithmetic), the merges included, and a save and a load keep it; (b) a «Tear look» value and a «Quick tear» made after
//        shots keep the shot holes, also through undo and redo; QN13 pinned: an undo of a «Quick tear» older than the shots drops them and a redo does not
//        bring them back; (e) two fresh hosts give the same holes for the same shots; ClothHolesCommand's shallow copy writes the block's own JSON
//   QG4h (headless, TearLookTest.Run; the lead's ruling of 19:3x) without a graphics device a shot makes no hole and writes cloth.holes.unavailable once per
//        load; the shots, their stain and the bodies 30 frames on are the bits of the option off
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2Next.Chara.Mosaic;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Bake;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class UndressTest
{
    // ------------------------------------------------------------ helpers (R2)

    /// <summary>One of the groups is asked for (-only), or every group runs.</summary>
    static bool WantAny(params string[] ids) => ids.Any(Want);

    /// <summary>A crossing of the bullet's line with a shown clothes renderer, computed here: the renderer, its distance along the line and the point in rest space.</summary>
    struct ShotCrossing
    {
        public SkinnedMeshRenderer Smr;
        public double T;
        public Vector3 Rest, World;
        public int Triangle;
        public Vector3 Bary;
    }

    /// <summary>The shown clothes renderers of a character as a shot reads them: under the eight clothes parts, enabled and active, not a mosaic member, not drawing the body.</summary>
    static List<SkinnedMeshRenderer> ShownClothes(Host h, string k)
    {
        var l = new List<SkinnedMeshRenderer>();
        var ctx = h.Rt.FindChara(k)?.Context;
        if (ctx?.Clothes == null) return l;
        for (int kind = 0; kind < 8 && kind < ctx.Clothes.Length; kind++)
        {
            var go = ctx.Clothes[kind];
            if (!go || !go.activeInHierarchy) continue;
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                if (s && s.enabled && s.sharedMesh && !MosaicSet.IsMember(s) && !ctx.DrawsBodyMaterials(s)) l.Add(s);
        }
        return l;
    }

    /// <summary>The rest positions of a renderer before its first hole: an untorn instance's source, else the renderer's own mesh (null when unreadable).</summary>
    static Vector3[] RestPositions(Host h, string k, SkinnedMeshRenderer s)
    {
        var inst = h.Part.CharaState(k)?.Instances.FirstOrDefault(i => i.Smr == s);
        var m = inst != null ? inst.Source : s.sharedMesh;
        return m && m.isReadable ? m.vertices : null;
    }

    /// <summary>Every crossing of the line from <paramref name="from"/> along <paramref name="dir"/> within <paramref name="length"/> with the shown clothes, in double.</summary>
    static List<ShotCrossing> LineCrossings(Host h, string k, Vector3 from, Vector3 dir, double length)
    {
        var all = new List<ShotCrossing>();
        var bake = new Mesh();
        try
        {
            foreach (var s in ShownClothes(h, k))
            {
                var rest = RestPositions(h, k, s);
                if (rest == null) continue;
                s.BakeMesh(bake, true);
                var v = bake.vertices;
                var tri = bake.triangles;
                var m = Matrix4x4.TRS(s.transform.position, s.transform.rotation, Vector3.one);
                int n = rest.Length;
                var found = new List<ShotCrossing>();
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    Vector3 a = m.MultiplyPoint3x4(v[tri[i]]), b = m.MultiplyPoint3x4(v[tri[i + 1]]), c = m.MultiplyPoint3x4(v[tri[i + 2]]);
                    if (!LineTriangle(from, dir, a, b, c, out double t, out double u, out double w) || t <= 0 || t > length) continue;
                    int ia = tri[i] % n, ib = tri[i + 1] % n, ic = tri[i + 2] % n;
                    double b0 = 1 - u - w;
                    var p = new Vector3((float)(b0 * rest[ia].x + u * rest[ib].x + w * rest[ic].x), (float)(b0 * rest[ia].y + u * rest[ib].y + w * rest[ic].y), (float)(b0 * rest[ia].z + u * rest[ib].z + w * rest[ic].z));
                    found.Add(new ShotCrossing { Smr = s, T = t, Rest = p, World = from + dir * (float)t, Triangle = i / 3, Bary = new Vector3((float)b0, (float)u, (float)w) });
                }
                found.Sort((x, y) => x.T.CompareTo(y.T));
                for (int j = 0; j < found.Count; j++)
                    if (j == 0 || found[j].T - found[j - 1].T >= ClothShotHoles.SameCrossing) all.Add(found[j]);
            }
        }
        finally { Object.DestroyImmediate(bake); }
        all.Sort((x, y) => x.T.CompareTo(y.T));
        return all;
    }

    // the line o + t d against triangle (a, b, c), both faces, in double: t and the barycentric weights u (on b) and w (on c)
    static bool LineTriangle(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out double t, out double u, out double w)
    {
        t = u = w = 0;
        double e1x = b.x - a.x, e1y = b.y - a.y, e1z = b.z - a.z, e2x = c.x - a.x, e2y = c.y - a.y, e2z = c.z - a.z;
        double px = d.y * e2z - d.z * e2y, py = d.z * e2x - d.x * e2z, pz = d.x * e2y - d.y * e2x;
        double det = e1x * px + e1y * py + e1z * pz;
        if (Math.Abs(det) < 1e-12) return false;
        double sx = o.x - a.x, sy = o.y - a.y, sz = o.z - a.z;
        u = (sx * px + sy * py + sz * pz) / det;
        if (u < 0 || u > 1) return false;
        double qx = sy * e1z - sz * e1y, qy = sz * e1x - sx * e1z, qz = sx * e1y - sy * e1x;
        w = (d.x * qx + d.y * qy + d.z * qz) / det;
        if (w < 0 || u + w > 1) return false;
        t = (e2x * qx + e2y * qy + e2z * qz) / det;
        return true;
    }

    /// <summary>A bone of a built character's body by name.</summary>
    static Transform BodyBone(Host h, string k, string name)
    {
        var b = h.Rt.FindChara(k)?.Context?.BodyBones;
        return b != null && b.TryGetValue(name, out var t) ? t : null;
    }

    /// <summary>A shot's line through her chest (cf_J_Spine03) or her left hip (cf_J_LegUp00_L, 4 cm up), from 6 units in front of her, towards her back.</summary>
    static (Vector3 from, Vector3 dir, Vector3 at) ShotLine(Host h, string k, bool hip)
    {
        var (fwd, _) = Axes(h, k);
        var bone = BodyBone(h, k, hip ? "cf_J_LegUp00_L" : "cf_J_Spine03");
        var at = bone ? bone.position + (hip ? Vector3.up * 0.4f : Vector3.zero) : h.Rt.FindChara(k).Root.transform.position + Vector3.up * (hip ? 8f : 12f);
        return (at + fwd * 6f, -fwd, at);
    }

    /// <summary>The shot holes the block holds per renderer name (in order).</summary>
    static Dictionary<string, List<ClothSmallHole>> ShotHolesOf(Host h, string k)
    {
        var d = new Dictionary<string, List<ClothSmallHole>>(StringComparer.Ordinal);
        foreach (var e in BlockOf(h, k).Looks)
            foreach (var x in e.Holes)
            {
                if (x.From != ClothSmallHole.FromShot) continue;
                if (!d.TryGetValue(e.Key.Renderer, out var l)) d[e.Key.Renderer] = l = new List<ClothSmallHole>();
                l.Add(x);
            }
        return d;
    }

    static int HoleCount(Host h, string k) => BlockOf(h, k).Looks.Sum(e => e.Holes.Count);

    /// <summary>Frames until no shot test waits and no hit is held (by real time, at most 30 s); the frames pumped.</summary>
    static int SettleShots(Host h)
    {
        int f = h.Until(() => { var s = ClothShotHoles.Of(h.Rt); return s == null || (s.Waiting == 0 && s.PendingHoles == 0); }, 30);
        h.Rt.ApplyNow();
        h.Frames(1);
        return f;
    }

    /// <summary>The crossings against the held holes, renderer by renderer, in order: the worst centre distance; false when names or counts differ.</summary>
    static bool HolesMatch(List<ShotCrossing> want, Dictionary<string, List<ClothSmallHole>> held, int skipPerRenderer, out double worst, out string text)
    {
        worst = 0;
        var byName = want.GroupBy(c => c.Smr.name).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        bool ok = byName.Count == held.Count && byName.Keys.All(held.ContainsKey);
        var parts = new List<string>();
        foreach (var kv in byName)
        {
            held.TryGetValue(kv.Key, out var l);
            int got = l == null ? 0 : l.Count - skipPerRenderer;
            parts.Add($"{kv.Key}: {kv.Value.Count} crossing(s), {got} hole(s)");
            if (got != kv.Value.Count) { ok = false; continue; }
            for (int i = 0; i < got; i++)
            {
                var c = kv.Value[i].Rest;
                var a = l[skipPerRenderer + i].At;
                double dd = Math.Sqrt((a.X - c.x) * (double)(a.X - c.x) + (a.Y - c.y) * (double)(a.Y - c.y) + (a.Z - c.z) * (double)(a.Z - c.z));
                worst = Math.Max(worst, dd);
            }
        }
        foreach (var kv in held) if (!byName.ContainsKey(kv.Key)) parts.Add($"{kv.Key}: holes {kv.Value.Count} where nothing crosses");
        text = string.Join("; ", parts);
        return ok && worst <= 0.01;
    }

    /// <summary>The scene's findings of a code for a node (the count of their writes).</summary>
    static int FindingCount(Host h, string code, string k) => h.Rt.Findings.Where(f => f.Code == code && f.NodeId == k).Sum(f => f.Count);

    /// <summary>The shot-hole statics as the app's defaults are, restored after <paramref name="a"/>.</summary>
    static void WithShotStatics(Action a)
    {
        float ray = ClothShotHoles.RayMs, size = ClothShotHoles.Size;
        bool on = ClothShotHoles.On;
        try { a(); }
        finally { ClothShotHoles.RayMs = ray; ClothShotHoles.Size = size; ClothShotHoles.On = on; }
    }

    /// <summary>A still BR-Chan with her top as cloth in the group's variant (TearTarget), the other garments not cloth; null host on failure (checked).</summary>
    static (Host h, string k, ClothGarmentKey top) ShotTarget(bool panel, string id)
    {
        var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
        if (Inst(h, k, key) == null) { Check(id + Vt(panel) + ": the top as cloth", false, "none"); h.Dispose(); return (null, null, default); }
        return (h, k, key);
    }

    // ------------------------------------------------------------ QG4h (headless; the lead's ruling of 19:3x)

    static void LookH_S1_NoDevice()
    {
        if (!WantAny("QG4h")) return;
        Group("QG4h", "without a graphics device a shot makes no hole and says so once per load (cloth.holes.unavailable); the shot and its stain are 6.7's to the bit with the option on and off", () =>
        {
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) { Check("QG4h: a headless row (no graphics device)", false, SystemInfo.graphicsDeviceType.ToString()); return; }
            bool blood = RagdollFx.ShowBlood;
            try
            {
                RagdollFx.ShowBlood = true;
                string off = ShotPairRun(false, false, out string stainOff, out int holesOff, out int findOff, out int leftOff);
                string on = ShotPairRun(true, false, out string stainOn, out int holesOn, out int findOn, out int leftOn);
                Info($"QG4h: off: {off}");
                Info($"QG4h: on:  {(on == off ? "the same text" : on)}");
                Info($"QG4h: stain: {(stainOff.Contains("stained True") ? stainOff + " / " + stainOn : "skipped headless (no device), not compared here")}");
                Check("QG4h: with shot holes on, the two shots (end, bodies, blows) and the bodies' poses 30 frames on are the bits of the option off (present: a body hit)",
                      on == off && off.Contains("hits 1"), on == off ? "equal" : "differ");
                Check("QG4h: on, no hole, cloth.holes.unavailable written once over two shots, both shots left alone (off: no finding, none left alone)",
                      holesOn == 0 && holesOff == 0 && findOn == 1 && findOff == 0 && leftOn == 2 && leftOff == 0, $"holes {holesOff} / {holesOn}, findings {findOff} / {findOn}, left alone {leftOff} / {leftOn}");
            }
            finally { RagdollFx.ShowBlood = blood; }
        });
    }

    /// <summary>
    /// A fresh host: BR-Chan with a body (her top as cloth with <paramref name="cloth"/>), two shots at her chest (the first with a stain), 30 frames: the shots and
    /// the poses in words (bits); <paramref name="stain"/> the stain's outcome and the wet block's bits.
    /// </summary>
    static string ShotPairRun(bool on, bool cloth, out string stain, out int holes, out int findings, out int left)
    {
        holes = findings = left = 0;
        stain = "";
        bool was = ClothShotHoles.On;
        ClothShotHoles.On = on;
        var h = NewHost();
        try
        {
            string k = BrChan(h);
            Idle(h, k);
            if (cloth) Use(h, k, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
            var part = h.Rt.GetPart<RagdollPart>();
            var built = part.Build(k, ExecuteOptions.NotRecorded);
            h.Frames(5);
            var body = part.BodyOf(k);
            if (!built.Ok || body == null) return "no body: " + built.Message;
            var (fwd, _) = Axes(h, k);
            var from = body.Part(RagdollParts.Chest).Rb.worldCenterOfMass + fwd * 8f;
            var shots = RagdollShots.For(h.Rt);
            var sb = new System.Text.StringBuilder();
            string B(float f) => BitConverter.SingleToInt32Bits(f).ToString("x8");
            for (int i = 0; i < 2; i++)
            {
                var r = shots.Fire(from, -fwd, from, 181f, false, i == 0);
                sb.Append($"shot {i}: hits {r.Hits}, end {B(r.End.x)},{B(r.End.y)},{B(r.End.z)}, stopped {r.Stopped}, wall {r.OnWall}; blows");
                stain += $"shot {i}: stained {r.Stained}, skipped {r.StainSkipped}; ";
                foreach (var b in r.Blows) sb.Append($" {b.Part?.Key ?? "prop"}:{B(b.J)}/{B(b.Applied)}");
                sb.Append("; ");
                h.Frames(1);
            }
            h.Frames(30);
            ulong pose = 1469598103934665603UL;
            foreach (var p in body.Parts)
                foreach (var f in new[] { p.Rb.position.x, p.Rb.position.y, p.Rb.position.z, p.Rb.rotation.x, p.Rb.rotation.y, p.Rb.rotation.z, p.Rb.rotation.w })
                    unchecked { pose ^= (uint)BitConverter.SingleToInt32Bits(f); pose *= 1099511628211UL; }
            var wet = ((CharaNodeState)h.Rt.Model.Find(k).State).Wet;
            sb.Append($"poses {pose:x16}");
            stain += $"stains {wet.Stains.Count}, wet block {Bits(wet.ToJson().Select(c => (float)c)):x16}";
            holes = HoleCount(h, k);
            findings = h.Rt.Findings.Where(f => f.Code == ClothShotHoles.HolesUnavailable).Sum(f => f.Count);
            left = ClothShotHoles.Of(h.Rt)?.NoDevice ?? 0;
            return sb.ToString();
        }
        finally { ClothShotHoles.On = was; h.Dispose(); }
    }

    // ------------------------------------------------------------ QG1, QG2

    static void LookR_S1_Shots()
    {
        if (!WantAny("QG1", "QG2")) return;
        using (var pl = new LookPipeline())
        {
            if (!Check("the production URP asset and a graphics device (R2's shot groups)", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;

            Group("QG1", "fx.shoot through BR-Chan's chest with no ragdoll: holes on exactly the garments the line crosses, centres within 0.01 of the crossing in rest space", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG1");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;   // every test in the shot's frame: the comparison is exact
                            var (from, dir, at) = ShotLine(h, k, false);
                            var want = LineCrossings(h, k, from, dir, RagdollShots.FreeTracer);
                            var reply = h.Ok(new { cmd = "fx.shoot", from = new[] { from.x, from.y, from.z }, target = new[] { at.x, at.y, at.z } }, "fx.shoot");
                            int frames = SettleShots(h);
                            var tgt = reply["target"]?.ToObject<float[]>();
                            var end = tgt != null && tgt.Length == 3 ? new Vector3(tgt[0], tgt[1], tgt[2]) : Vector3.positiveInfinity;
                            var keys = string.Join(",", reply.Properties().Select(p => p.Name).Where(n => n != "ok" && n != "id" && n != "cmd").OrderBy(n => n, StringComparer.Ordinal));
                            Check($"QG1{vt}: the reply is 6.7's (hits, muzzle, target; hits 0 with no world) and its target is the free tracer's end, {RagdollShots.FreeTracer} units on (the end with no world)",
                                  keys == "hits,muzzle,target" && (int?)reply["hits"] == 0 && (end - (from + dir * RagdollShots.FreeTracer)).magnitude < 1e-2f, $"members {keys}, hits {reply["hits"]}, target {V(end)}");
                            var held = ShotHolesOf(h, k);
                            bool ok = HolesMatch(want, held, 0, out double worst, out string text);
                            Info($"QG1{vt}: crossings {want.Count} on {want.Select(c => c.Smr.name).Distinct().Count()} garment(s), frames to the block {frames}; {text}; the worst centre {G(worst)} units");
                            Check($"QG1{vt}: holes on exactly the garments the line crosses, as many as its crossings, centres within 0.01 in rest space (present: {want.Select(c => c.Smr.name).Distinct().Count()} garment(s) crossed >= 1)",
                                  ok && want.Count >= 1, text);
                        }
                        finally { h.Dispose(); }
                    });
            });

            Group("QG2", "with a ragdoll world: holes on the crossings of [muzzle, end] including exit holes, none beyond the end", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG2");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            var built = h.Rt.GetPart<RagdollPart>().Build(k, ExecuteOptions.NotRecorded);
                            h.Frames(5);
                            var body = h.Rt.GetPart<RagdollPart>().BodyOf(k);
                            if (!Check($"QG2{vt}: a body", built.Ok && body != null, built.Message ?? "")) return;
                            var chest = body.Part(RagdollParts.Chest).Rb.worldCenterOfMass;
                            var (fwd, _) = Axes(h, k);
                            var from = chest + fwd * 6f;
                            var dir = -fwd;
                            var want = LineCrossings(h, k, from, dir, RagdollShots.FreeTracer);
                            var r = RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false);
                            int hits = r.Hits;
                            float len = Vector3.Dot(r.End - from, dir);
                            float firstBody = r.Blows.Count > 0 ? (r.Blows[0].Part != null ? Vector3.Dot(r.Blows[0].Part.Rb.worldCenterOfMass - from, dir) : 0f) : 0f;
                            var inside = want.Where(c => c.T <= len).ToList();
                            int beyond = want.Count - inside.Count, exits = inside.Count(c => c.T > firstBody);
                            SettleShots(h);
                            var held = ShotHolesOf(h, k);
                            bool ok = HolesMatch(inside, held, 0, out double worst, out string text);
                            Info($"QG2{vt}: bodies hit {hits}, blows {r.Blows.Count}, the end {F(len, 2)} units on ({(r.Stopped ? (r.OnWall ? "a wall" : "it ran out") : "free")}); crossings {want.Count}, within the end {inside.Count} (after the first body's centre {exits}), beyond it {beyond}; {text}; worst {G(worst)}");
                            Check($"QG2{vt}: holes on exactly the crossings of [muzzle, end], exit holes included, none beyond the end (present: bodies hit {hits} >= 1, exit crossings {exits})",
                                  ok && hits >= 1 && exits >= 1, text);
                        }
                        finally { h.Dispose(); }
                    });
            });
        }
    }

    // ------------------------------------------------------------ QG3

    static void LookR_S2_Playing()
    {
        if (!WantAny("QG3")) return;
        using (var pl = new LookPipeline())
        {
            if (!Check("the production URP asset and a graphics device (QG3)", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
            Group("QG3", "a shot while Idle plays: the holes in that frame, rest centres constant over 60 frames, the drawn cut set on the hole's place now", () =>
            {
                if (!MarkDeclared) { Check("QG3: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG3");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            Idle(h, k, 0f, 1f);   // the idle row plays
                            h.Frames(10);
                            var (from, dir, at) = ShotLine(h, k, false);
                            var want = LineCrossings(h, k, from, dir, RagdollShots.FreeTracer);
                            var first = want.FirstOrDefault(c => c.Smr.name == TopRenderer);
                            int before = HoleCount(h, k);
                            RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false);
                            h.Frames(1);
                            int after1 = HoleCount(h, k);
                            var held = ShotHolesOf(h, k);
                            held.TryGetValue(TopRenderer, out var mine);
                            if (!Check($"QG3{vt}: the shot's holes are in the block after the shot's frame (present: crossings {want.Count}, the top's {want.Count(c => c.Smr.name == TopRenderer)})",
                                       first.Smr != null && after1 - before == want.Count && mine != null && mine.Count >= 1, $"holes {before} -> {after1}")) return;
                            var bits = mine.Select(x => (BitConverter.SingleToInt32Bits(x.At.X), BitConverter.SingleToInt32Bits(x.At.Y), BitConverter.SingleToInt32Bits(x.At.Z))).ToList();
                            int changed = 0;
                            var bake = new Mesh();
                            Vector3 WorldNow()
                            {
                                first.Smr.BakeMesh(bake, true);
                                var v = bake.vertices; var t = bake.triangles;
                                var m = Matrix4x4.TRS(first.Smr.transform.position, first.Smr.transform.rotation, Vector3.one);
                                int i = 3 * first.Triangle;
                                return m.MultiplyPoint3x4(first.Bary.x * v[t[i]] + first.Bary.y * v[t[i + 1]] + first.Bary.z * v[t[i + 2]]);
                            }
                            try
                            {
                                var p1 = WorldNow();
                                for (int f = 0; f < 60; f++)
                                {
                                    h.Frames(1);
                                    ShotHolesOf(h, k).TryGetValue(TopRenderer, out var l);
                                    var now = l?.Select(x => (BitConverter.SingleToInt32Bits(x.At.X), BitConverter.SingleToInt32Bits(x.At.Y), BitConverter.SingleToInt32Bits(x.At.Z))).ToList();
                                    if (now == null || !now.SequenceEqual(bits)) changed++;
                                }
                                var p60 = WorldNow();
                                Check($"QG3{vt}: the top's hole centres keep their bits over 60 frames while the idle row plays (present: the hole's place moved {F((p60 - p1).magnitude, 4)} units in the world)",
                                      changed == 0, $"{changed} frame(s) changed");
                                // the drawn cut set: centred on the hole's place now; after a root move of 1 unit too; a camera on the old place sees it off centre
                                var (fwd, right) = Axes(h, k);
                                var all = h.Rt.FindChara(k).Root.GetComponentsInChildren<Renderer>(true).ToList();
                                var r1 = CentredCut(h, first.Smr, all, p60, fwd, out int n1, out double off1, out double req1);
                                var root = h.Rt.FindChara(k).Root.transform.position;
                                h.Ok(new { cmd = "obj.transform", key = k, pos = new[] { root.x + right.x, root.y + right.y, root.z + right.z } }, "the root moved 1 unit");
                                h.Rt.ApplyNow();
                                h.Frames(2);
                                var p2 = WorldNow();
                                var r2 = CentredCut(h, first.Smr, all, p2, fwd, out int n2, out double off2, out double req2);
                                var r3 = CentredCut(h, first.Smr, all, p60, fwd, out int n3, out double off3, out double req3);
                                Info($"QG3{vt}: cut px {n1} centred off by {F(off1, 1)} px (equivalent radius {F(req1, 1)}); after the move {n2} off by {F(off2, 1)} px (r {F(req2, 1)}); the camera on the old place: {n3} off by {F(off3, 1)} px; the place moved {F((p2 - p60).magnitude, 3)} units");
                                Check($"QG3{vt}: the drawn cut set (the pixels the mark changes) lies on the hole's place now, before and after the root moved 1 unit (centroid within max(3 px, 0.25 x its equivalent radius) of the image centre; present: cut px {n1} > 0)",
                                      n1 > 0 && n2 > 0 && off1 <= Math.Max(3, 0.25 * req1) && off2 <= Math.Max(3, 0.25 * req2), $"off {F(off1, 1)} / {F(off2, 1)} px");
                                Check($"QG3{vt}: control: a camera on the hole's old place sees the cut set off centre by more than three times that", n3 == 0 || off3 > 3 * Math.Max(3, 0.25 * req2), $"off {F(off3, 1)} px, cut px {n3}");
                            }
                            finally { Object.DestroyImmediate(bake); }
                        }
                        finally { h.Dispose(); }
                    });
            });
        }
    }

    /// <summary>
    /// The pixels the renderer's mark changes (the renderer drawn alone, its mark on against off) from 2.5 units in front of a point, looking at it: their count, their
    /// centroid's distance from the image centre and their equivalent radius (px).
    /// </summary>
    static bool[] CentredCut(Host h, Renderer r, List<Renderer> hide, Vector3 at, Vector3 fwd, out int count, out double off, out double req)
    {
        bool[] m;
        var others = hide.Where(x => x && x != r && !x.forceRenderingOff).ToList();
        foreach (var x in others) x.forceRenderingOff = true;
        try
        {
            var cam = LookCam(h, at + fwd * 2.5f, at, 30f);
            var on = LookShot(h, cam);
            SwitchMark(r, false);
            var plain = LookShot(h, cam);
            m = DiffMask(on, plain);
            count = m.Count(x => x);
        }
        finally
        {
            SwitchMark(r, true);
            foreach (var x in others) if (x) x.forceRenderingOff = false;
        }
        off = req = 0;
        if (count == 0) return m;
        const int W = 1280, H = 720;
        double sx = 0, sy = 0;
        for (int i = 0; i < m.Length; i++) if (m[i]) { sx += i % W; sy += i / W; }
        double cx = sx / count + 0.5, cy = sy / count + 0.5;
        off = Math.Sqrt((cx - W / 2.0) * (cx - W / 2.0) + (cy - H / 2.0) * (cy - H / 2.0));
        req = Math.Sqrt(count / Math.PI);
        return m;
    }

    // ------------------------------------------------------------ QG4 - QG7

    static void LookR_S3_Rules()
    {
        if (!WantAny("QG4", "QG5", "QG6", "QG7")) return;
        using (var pl = new LookPipeline())
        {
            if (!Check("the production URP asset and a graphics device (QG4-QG7)", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
            Group("QG4", "studio.shotHoles off: no hole; on: holes", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG4");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            var (from, dir, _) = ShotLine(h, k, false);
                            ClothShotHoles.On = false;
                            long reads = WetTargets.SharedReads;
                            int h0 = HoleCount(h, k);
                            RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false);
                            h.Frames(3);
                            int h1 = HoleCount(h, k);
                            bool none = h1 == h0 && ClothShotHoles.Of(h.Rt) == null && WetTargets.SharedReads == reads;
                            ClothShotHoles.On = true;
                            RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false);
                            SettleShots(h);
                            int h2 = HoleCount(h, k);
                            Check($"QG4{vt}: off, a shot makes no hole, no shot-hole part and no shared read (present: on, the same shot makes {h2 - h1} hole(s) > 0)", none && h2 > h1,
                                  $"off: holes {h0} -> {h1}, part {(ClothShotHoles.Of(h.Rt) == null ? "none" : "made")}; on: {h1} -> {h2}");
                        }
                        finally { h.Dispose(); }
                    });
                // the stain with shot holes on and off, a stain really made (the lead's ruling of 20:0x): the shared skinned read gives the stain the same values
                bool blood = RagdollFx.ShowBlood;
                try
                {
                    RagdollFx.ShowBlood = true;
                    string off = ShotPairRun(false, true, out string stainOff, out _, out _, out _);
                    string on = ShotPairRun(true, true, out string stainOn, out int holesOn, out _, out _);
                    Info($"QG4: stain pair off: {off} | {stainOff}");
                    Info($"QG4: stain pair on:  {(on == off ? "the same shots and poses" : on)} | {(stainOn == stainOff ? "the same stain" : stainOn)}; holes with the option on {holesOn}");
                    Check($"QG4: with shot holes on, a shot's stain (its outcome and the wet block), the shots (end, bodies, blows) and the bodies 30 frames on are the bits of the option off (present: stained True, holes on {holesOn} > 0)",
                          on == off && stainOn == stainOff && stainOff.Contains("stained True") && holesOn > 0, on == off && stainOn == stainOff ? "equal" : "differ");
                }
                finally { RagdollFx.ShowBlood = blood; }
            });

            Group("QG5", "the 65th hole: the two nearest merge into their bounding sphere, the new hole is made, cloth.holes.merged once", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG5");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            var (from, dir, _) = ShotLine(h, k, false);
                            var want = LineCrossings(h, k, from, dir, RagdollShots.FreeTracer).Where(c => c.Smr.name == TopRenderer).ToList();
                            // 64 tool holes on the top, far from the line's crossings: one pair 0.01 apart (the nearest), the rest on a spread of source vertices
                            var src = Inst(h, k, top).Source.vertices;
                            var place = new List<(Vector3 rest, float r)>();
                            for (int i = 0; place.Count < 62 && i < src.Length; i += Math.Max(1, src.Length / 400))
                            {
                                var p = src[i];
                                if (want.Any(c => (c.Rest - p).magnitude < 0.6f) || place.Any(q => (q.rest - p).magnitude < 0.12f)) continue;
                                place.Add((p, 0.02f));
                            }
                            var pa = place[0].rest;
                            place.Insert(1, (pa + Vector3.right * 0.01f, 0.02f));
                            var far = src.OrderByDescending(p => want.Count == 0 ? 0 : (p - want[0].Rest).magnitude).First();
                            while (place.Count < 64) place.Add((far + Vector3.up * 0.2f * place.Count, 0.02f));
                            int n0 = AddHoles(h, k, top, place);
                            var expect = BlockOf(h, k).FindLook(top).Holes.Select(x => (c: new Vector3(x.At.X, x.At.Y, x.At.Z), r: x.R)).ToList();
                            foreach (var c in want) ExpectAdd(expect, c.Rest, ClothShotHoles.Size);
                            int merged0 = FindingCount(h, ClothFindings.HolesMerged, k);
                            RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false);
                            SettleShots(h);
                            var got = BlockOf(h, k).FindLook(top).Holes;
                            double worst = got.Count == expect.Count ? got.Select((x, i) => Math.Max((new Vector3(x.At.X, x.At.Y, x.At.Z) - expect[i].c).magnitude, Math.Abs(x.R - expect[i].r))).Max() : double.PositiveInfinity;
                            int merged1 = FindingCount(h, ClothFindings.HolesMerged, k);
                            Check($"QG5{vt}: with 64 held, each new hole merges the nearest two into their bounding sphere first and is made (64 after; this file's arithmetic within 1e-5; present: 64 held, {want.Count} crossing(s) of the top)",
                                  n0 == 64 && want.Count >= 1 && got.Count == 64 && worst <= 1e-5 && got.Skip(64 - want.Count).All(x => x.From == ClothSmallHole.FromShot), $"held {n0} -> {got.Count}, worst {G(worst)}");
                            RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false);
                            SettleShots(h);
                            int merged2 = FindingCount(h, ClothFindings.HolesMerged, k);
                            Check($"QG5{vt}: cloth.holes.merged is written once for the renderer (after two merging shots)", merged0 == 0 && merged1 == 1 && merged2 == 1, $"{merged0} -> {merged1} -> {merged2}");
                        }
                        finally { h.Dispose(); }
                    });
            });

            Group("QG6", "a cloth and a non-cloth garment both take holes (the instance's copy, a look copy), both marked", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG6");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            var (f1, d1, _) = ShotLine(h, k, false);
                            var (f2, d2, _) = ShotLine(h, k, true);
                            var other = LineCrossings(h, k, f2, d2, RagdollShots.FreeTracer).Select(c => c.Smr).FirstOrDefault(s => s != Inst(h, k, top).Smr);
                            RagdollShots.For(h.Rt).Fire(f1, d1, f1, 181f, false);
                            RagdollShots.For(h.Rt).Fire(f2, d2, f2, 181f, false);
                            SettleShots(h);
                            var look = LookOf(h, k);
                            var rc = look?.RowOf(Inst(h, k, top).Smr);
                            var rn = other ? look?.RowOf(other) : null;
                            bool cloth = rc != null && rc.IsCloth && rc.LookCopy == null && rc.Holes.Count >= 1 && rc.Mark == ClothLook.MarkOn && Inst(h, k, top).Smr.sharedMesh == Inst(h, k, top).Copy;
                            bool notCloth = rn != null && !rn.IsCloth && rn.LookCopy != null && other.sharedMesh == rn.LookCopy && rn.Holes.Count >= 1 && rn.Mark == ClothLook.MarkOn;
                            Check($"QG6{vt}: the cloth top's holes on its instance's copy and the non-cloth {(other ? other.name : "-")}'s on a look copy, both marked",
                                  cloth && notCloth, $"top: {(rc == null ? "no row" : $"cloth {rc.IsCloth}, look copy {(rc.LookCopy ? "yes" : "no")}, holes {rc.Holes.Count}, mark {rc.Mark}")}; other: {(rn == null ? "no row" : $"cloth {rn.IsCloth}, look copy {(rn.LookCopy ? "yes" : "no")}, holes {rn.Holes.Count}, mark {rn.Mark}")}");
                        }
                        finally { h.Dispose(); }
                    });
            });

            Group("QG7", "an unreadable mesh: no hole, the refusal line cloth.look.unreadable once", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG7");
                        if (h == null) return;
                        Mesh locked = null, was = null;
                        SkinnedMeshRenderer smr = null;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            var (f2, d2, _) = ShotLine(h, k, true);
                            smr = LineCrossings(h, k, f2, d2, RagdollShots.FreeTracer).Select(c => c.Smr).FirstOrDefault(s => s != Inst(h, k, top).Smr);
                            if (!Check($"QG7{vt}: a non-cloth garment on the hip line (present)", smr != null)) return;
                            was = smr.sharedMesh;
                            locked = Object.Instantiate(was);
                            locked.name = was.name;
                            locked.UploadMeshData(true);   // no longer readable
                            smr.sharedMesh = locked;
                            int u0 = FindingCount(h, ClothFindings.LookUnreadable, k);
                            var shots = ClothShotHoles.For(h.Rt);
                            int refused0 = shots.Refused;
                            RagdollShots.For(h.Rt).Fire(f2, d2, f2, 181f, false);
                            RagdollShots.For(h.Rt).Fire(f2, d2, f2, 181f, false);
                            SettleShots(h);
                            ShotHolesOf(h, k).TryGetValue(smr.name, out var l);
                            int u1 = FindingCount(h, ClothFindings.LookUnreadable, k);
                            Check($"QG7{vt}: {smr.name} unreadable: no hole on it, the refusal written once over two shots (present: refused {shots.Refused - refused0} >= 2)",
                                  (l == null || l.Count == 0) && shots.Refused - refused0 >= 2 && u1 - u0 == 1, $"holes {(l == null ? 0 : l.Count)}, refused {shots.Refused - refused0}, findings {u0} -> {u1}");
                        }
                        finally
                        {
                            if (smr && was) smr.sharedMesh = was;
                            if (locked) Object.DestroyImmediate(locked);
                            h.Dispose();
                        }
                    });
            });
        }
    }

    // the merge of S's rule (10.3), on this file's own arithmetic: at 64, the nearest pair (ties: the lowest indices) becomes the smallest sphere bounding both at the older's place
    static void ExpectAdd(List<(Vector3 c, float r)> l, Vector3 c, float r)
    {
        while (l.Count >= 64)
        {
            int bi = -1, bj = -1;
            double best = double.PositiveInfinity;
            for (int i = 0; i < l.Count; i++)
                for (int j = i + 1; j < l.Count; j++)
                {
                    double dx = (double)l[i].c.x - l[j].c.x, dy = (double)l[i].c.y - l[j].c.y, dz = (double)l[i].c.z - l[j].c.z;
                    double d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (d < best) { best = d; bi = i; bj = j; }
                }
            var a = l[bi]; var b = l[bj];
            double dd = best;
            (Vector3, float) m;
            if (dd + Math.Min(a.r, b.r) <= Math.Max(a.r, b.r)) m = a.r >= b.r ? a : b;
            else
            {
                double R = (dd + a.r + b.r) / 2;
                double s = dd > 0 ? (R - a.r) / dd : 0;
                m = (new Vector3((float)(a.c.x + (b.c.x - (double)a.c.x) * s), (float)(a.c.y + (b.c.y - (double)a.c.y) * s), (float)(a.c.z + (b.c.z - (double)a.c.z) * s)), (float)R);
            }
            l[bi] = m;
            l.RemoveAt(bj);
        }
        l.Add((c, r));
    }

    // ------------------------------------------------------------ QG8, QG9, QU4, QB4

    /// <summary>(QG8m) A fingerprint of the holes the look's rows hold (rows in order, each hole's centre, radius and seed bits): it changes when the look follows holes.</summary>
    static long RowHolesSig(ClothLook look)
    {
        if (look == null) return 0;
        long s = 17;
        foreach (var r in look.Rows)
        {
            s = s * 31 + r.Holes.Count;
            foreach (var x in r.Holes)
                s = ((s * 31 + BitConverter.SingleToInt32Bits(x.At.X)) * 31 + BitConverter.SingleToInt32Bits(x.At.Y)) * 31 + BitConverter.SingleToInt32Bits(x.At.Z) +
                    BitConverter.SingleToInt32Bits(x.R) * 7L + x.Seed * 13L;
        }
        return s;
    }

    static void LookR_S4_Life()
    {
        if (!WantAny("QG8", "QG8b", "QG8m", "QU4", "QG9", "QB4")) return;
        using (var pl = new LookPipeline())
        {
            if (!Check("the production URP asset and a graphics device (QG8, QG8b, QG8m, QU4, QG9, QB4)", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
            // QG8 restated for the coalesced reveal (the lead's ruling of 20:05 (2), Rc's 322e86fe; R2b, the lead's ruling of 23:0x): exactly one reveal, no coverage
            // computed while the shots come, the reveal between RefreshMs and RefreshMs + 100 ms after the last hit, and it computes the coverage
            Group("QG8", "ten shots in 0.5 s: one reveal, none while the shots come, between cloth.lookRefreshMs and RefreshMs + 100 ms after the last hit", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG8");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            var (from, dir, _) = ShotLine(h, k, false);
                            var shots = RagdollShots.For(h.Rt);
                            shots.Fire(from, dir, from, 181f, false);   // the rows exist before the ten
                            SettleShots(h);
                            var wait = Stopwatch.StartNew();
                            while (wait.Elapsed.TotalMilliseconds < ClothLook.RefreshMs + 100) { h.Frames(1); System.Threading.Thread.Sleep(1); }
                            var look = LookOf(h, k);
                            var holes = ClothShotHoles.For(h.Rt);
                            int r0 = look?.Reveals ?? 0, made0 = holes.HolesMade;
                            long cov0 = ClothMasks.LookCoverages, covEarly = -1;
                            bool revealCovered = false;
                            double masksAtReveal = -1, longestStep = 0;
                            var clock = Stopwatch.StartNew();
                            double lastHit = -1, lastReveal = -1;
                            int reveals = r0, made = made0;
                            void Watch()
                            {
                                double t0 = clock.Elapsed.TotalMilliseconds;
                                long covBefore = ClothMasks.LookCoverages;
                                h.Frames(1);
                                var lk = h.Part.CharaState(k)?.Look;
                                if (lk != null && lk.Reveals != reveals)
                                {
                                    if (reveals == r0)
                                    {
                                        covEarly = covBefore - cov0;   // the coverages computed from the first of the ten until the reveal's frame
                                        revealCovered = ClothMasks.LookCoverages > covBefore;
                                        masksAtReveal = h.Part.CharaState(k)?.Masks?.LastMs ?? -1;
                                    }
                                    reveals = lk.Reveals;
                                    lastReveal = clock.Elapsed.TotalMilliseconds;
                                }
                                if (holes.HolesMade != made) { made = holes.HolesMade; lastHit = clock.Elapsed.TotalMilliseconds; }
                                System.Threading.Thread.Sleep(1);
                                if (lastHit >= 0 && lastReveal < lastHit) longestStep = Math.Max(longestStep, clock.Elapsed.TotalMilliseconds - t0);
                            }
                            for (int i = 0; i < 10; i++)
                            {
                                double due = i * 50.0;
                                while (clock.Elapsed.TotalMilliseconds < due) Watch();
                                shots.Fire(from, dir, from, 181f, false);
                                Watch();
                            }
                            double end = clock.Elapsed.TotalMilliseconds + ClothLook.RefreshMs + 300;
                            while (clock.Elapsed.TotalMilliseconds < end) Watch();
                            int n = reveals - r0;
                            double late = lastReveal - lastHit;
                            Info($"QG8{vt}: ten shots over {F(lastHit, 0)} ms of the clock, holes {made - made0}; reveals {n}, the last at {F(lastReveal, 0)} ms, {F(late, 0)} ms after the last hit " +
                                 $"(RefreshMs {ClothLook.RefreshMs}; the longest watch step from the first hit to the reveal {F(longestStep, 1)} ms); coverages computed before the reveal's frame {covEarly}, in it {(revealCovered ? "yes" : "no")} (the masks' refresh {F(masksAtReveal, 2)} ms)");
                            Check($"QG8{vt}: exactly one reveal, no coverage computed while the shots come, the reveal between cloth.lookRefreshMs and RefreshMs + 100 ms after the last hit " +
                                  $"(present: the ten shots made {made - made0} >= 10 holes and the reveal computed the coverage)",
                                  made - made0 >= 10 && n == 1 && covEarly == 0 && revealCovered && late >= ClothLook.RefreshMs && late <= ClothLook.RefreshMs + 100,
                                  $"reveals {n}, the reveal {F(late, 0)} ms after the last hit, coverages before it {covEarly}, in its frame {(revealCovered ? "yes" : "no")}");
                        }
                        finally { h.Dispose(); }
                    });
            });

            // QG8b (R2b, the lead's ruling of 23:0x; QN15's one-second leg): shots every 100 ms for 1.5 s on rows made before: exactly two reveals, the first while the
            // shots still come, 4 x RefreshMs (+ 0..100 ms) after the first hit, the second RefreshMs (+ 0..100 ms) after the last hit; no coverage outside their frames
            Group("QG8b", "shots every 100 ms for 1.5 s: two reveals, the one-second leg while the shots come and the quiet one after the last hit, no coverage between", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG8b");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            var (from, dir, _) = ShotLine(h, k, false);
                            var shots = RagdollShots.For(h.Rt);
                            shots.Fire(from, dir, from, 181f, false);   // the rows exist before the sixteen
                            SettleShots(h);
                            var wait = Stopwatch.StartNew();
                            while (wait.Elapsed.TotalMilliseconds < ClothLook.RefreshMs + 100) { h.Frames(1); System.Threading.Thread.Sleep(1); }
                            var look = LookOf(h, k);
                            var holes = ClothShotHoles.For(h.Rt);
                            int r0 = look?.Reveals ?? 0, made0 = holes.HolesMade;
                            long covOutside = 0;
                            var events = new List<(double at, bool covered)>();
                            var clock = Stopwatch.StartNew();
                            double firstHit = -1, lastHit = -1, longestStep = 0;
                            int reveals = r0, made = made0;
                            void Watch()
                            {
                                double t0 = clock.Elapsed.TotalMilliseconds;
                                long covBefore = ClothMasks.LookCoverages;
                                h.Frames(1);
                                long cov = ClothMasks.LookCoverages - covBefore;
                                var lk = h.Part.CharaState(k)?.Look;
                                if (lk != null && lk.Reveals != reveals)
                                {
                                    for (int i = reveals; i < lk.Reveals; i++) events.Add((clock.Elapsed.TotalMilliseconds, cov > 0));
                                    reveals = lk.Reveals;
                                }
                                else covOutside += cov;
                                if (holes.HolesMade != made) { made = holes.HolesMade; lastHit = clock.Elapsed.TotalMilliseconds; if (firstHit < 0) firstHit = lastHit; }
                                System.Threading.Thread.Sleep(1);
                                if (firstHit >= 0) longestStep = Math.Max(longestStep, clock.Elapsed.TotalMilliseconds - t0);
                            }
                            for (int i = 0; i < 16; i++)
                            {
                                double due = i * 100.0;
                                while (clock.Elapsed.TotalMilliseconds < due) Watch();
                                shots.Fire(from, dir, from, 181f, false);
                                Watch();
                            }
                            double end = clock.Elapsed.TotalMilliseconds + ClothLook.RefreshMs + 300;
                            while (clock.Elapsed.TotalMilliseconds < end) Watch();
                            double leg = 4.0 * ClothLook.RefreshMs, q = ClothLook.RefreshMs;
                            string evText = string.Join(", ", events.Select(e => $"{F(e.at, 0)} ms (coverage {(e.covered ? "yes" : "no")})"));
                            Info($"QG8b{vt}: sixteen shots, the first hit at {F(firstHit, 0)} ms, the last at {F(lastHit, 0)} ms of the clock, holes {made - made0}; reveals {events.Count} [{evText}]; " +
                                 $"coverages outside the reveals' frames {covOutside}; the longest watch step {F(longestStep, 1)} ms (RefreshMs {ClothLook.RefreshMs})");
                            bool two = events.Count == 2;
                            double d1 = two ? events[0].at - firstHit : -1, d2 = two ? events[1].at - lastHit : -1;
                            Check($"QG8b{vt}: exactly two reveals: the first while the shots still come, 4 x RefreshMs to + 100 ms after the first hit; the second RefreshMs to + 100 ms after the last hit; " +
                                  $"no coverage outside their frames (present: the shots made {made - made0} >= 16 holes and each reveal computed the coverage)",
                                  made - made0 >= 16 && two && events[0].at < lastHit && d1 >= leg && d1 <= leg + 100 && d2 >= q && d2 <= q + 100 && covOutside == 0 && events.All(e => e.covered),
                                  $"reveals {events.Count}, the first {F(d1, 0)} ms after the first hit, the second {F(d2, 0)} ms after the last hit, coverages outside {covOutside}");
                        }
                        finally { h.Dispose(); }
                    });
            });

            // QG8m (R2b, the lead's ruling of 23:0x: a merge made by a shot is a shot's change): a 3-second burst paced at 60 frames a second (20 shots a second
            // through her chest, still) that passes 64 holes on a renderer: every reveal due by the shot rule (RefreshMs after the last followed hit, or 4 x RefreshMs
            // after the first hit followed since the previous reveal; read from the frames' clock), at most 4 while the shots come and exactly one after the last hit
            Group("QG8m", "a paced 3-second burst past 64 holes: every reveal by the shot rule (none at once on a hit's frame after the cap), at most 4 while the shots come, one after", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG8m");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 1.0f;   // the product's default budget
                            var (from, dir, _) = ShotLine(h, k, false);
                            var shots = RagdollShots.For(h.Rt);
                            var holes = ClothShotHoles.For(h.Rt);
                            int made0 = holes.HolesMade;
                            int tail = Mathf.CeilToInt((ClothLook.RefreshMs + 300) * 60f / 1000f);
                            // per frame: its start and length on the clock, a follow in it (a mark written or a narrow follow), the reveals counted in it, rows at the cap
                            var at = new List<double>();
                            var len = new List<double>();
                            var follow = new List<bool>();
                            var rv = new List<int>();
                            var capped = new List<int>();
                            var clock = Stopwatch.StartNew();
                            for (int f = 0; f < 180 + tail; f++)
                            {
                                double due = f * 1000.0 / 60.0;
                                while (clock.Elapsed.TotalMilliseconds < due)
                                {
                                    if (due - clock.Elapsed.TotalMilliseconds > 2.0) System.Threading.Thread.Sleep(1);
                                    else System.Threading.Thread.SpinWait(64);
                                }
                                double t0 = clock.Elapsed.TotalMilliseconds;
                                var lk0 = h.Part.CharaState(k)?.Look;
                                int r0 = lk0?.Reveals ?? 0;
                                long sig0 = RowHolesSig(lk0);
                                if (f < 180 && f % 3 == 0) shots.Fire(from, dir, from, 181f, false);
                                h.Frames(1);
                                var lk = h.Part.CharaState(k)?.Look;
                                at.Add(t0);
                                len.Add(clock.Elapsed.TotalMilliseconds - t0);
                                follow.Add(lk != lk0 || RowHolesSig(lk) != sig0);   // the look's rows took holes in this frame (a hit followed)
                                rv.Add(lk == null ? 0 : lk != lk0 ? lk.Reveals : lk.Reveals - r0);
                                capped.Add(lk == null ? 0 : lk.Rows.Count(r => r.Holes.Count >= ClothLimits.MaxHoles));
                            }
                            SettleShots(h);
                            int n = at.Count;
                            int lastFollow = follow.LastIndexOf(true);
                            int capAt = capped.FindIndex(c => c > 0);
                            double leg = 4.0 * ClothLook.RefreshMs, q = ClothLook.RefreshMs;
                            // each reveal frame r is due by the rule when (frames' clock, necessary conditions): quiet - the frame's end at least RefreshMs after the start of the
                            // last follow frame before it; the one-second leg - its end at least 4 x RefreshMs after the start of the first follow frame after the previous reveal
                            var bad = new List<string>();
                            var list = new List<string>();
                            int prev = -1;
                            for (int r = 0; r < n; r++)
                            {
                                if (rv[r] == 0) continue;
                                double end = at[r] + len[r];
                                int lastF = -1, firstF = -1;
                                for (int j = r - 1; j > prev; j--) if (follow[j]) { lastF = j; break; }
                                for (int j = prev + 1; j < r; j++) if (follow[j]) { firstF = j; break; }
                                if (follow[r] && firstF < 0) firstF = r;
                                bool quiet = lastF >= 0 && !follow[r] && end - at[lastF] >= q;
                                bool second = firstF >= 0 && end - at[firstF] >= leg;
                                string what = quiet ? "quiet" : second ? "one-second leg" : "at once";
                                list.Add($"{F(at[r], 0)} ms ({what}{(follow[r] ? ", a hit's frame" : "")}{(capAt >= 0 && r >= capAt ? ", after the cap" : "")}{(rv[r] > 1 ? $", {rv[r]} reveals" : "")})");
                                if (!quiet && !second) bad.Add(F(at[r], 0) + " ms");
                                prev = r;
                            }
                            int during = Enumerable.Range(0, n).Where(r => rv[r] > 0 && r <= lastFollow).Sum(r => rv[r]);
                            int after = Enumerable.Range(0, n).Where(r => rv[r] > 0 && r > lastFollow).Sum(r => rv[r]);
                            int followsAfterCap = capAt < 0 ? 0 : Enumerable.Range(capAt, n - capAt).Count(r => follow[r]);
                            Info($"QG8m{vt}: 60 shots, holes {holes.HolesMade - made0}; the 180 frames took {F(at[179] + len[179], 0)} ms of the clock; a row at {ClothLimits.MaxHoles} holes from " +
                                 $"{(capAt < 0 ? "never" : F(at[capAt], 0) + " ms")}, follows after it {followsAfterCap}; the last follow at {(lastFollow < 0 ? "-" : F(at[lastFollow], 0) + " ms")}; " +
                                 $"reveals {during} while the shots come, {after} after [{string.Join(", ", list)}] (RefreshMs {ClothLook.RefreshMs})");
                            Check($"QG8m{vt}: every reveal by the shot rule (none at once on a hit's frame after the cap), at most 4 while the shots come, exactly one after the last hit " +
                                  $"(present: a row passed {ClothLimits.MaxHoles} holes and took {followsAfterCap} follows after it)",
                                  capAt >= 0 && followsAfterCap >= 5 && bad.Count == 0 && during <= 4 && after == 1,
                                  $"reveals not due by the rule {bad.Count}{(bad.Count > 0 ? " [" + string.Join(", ", bad.Take(8)) + "]" : "")}, while the shots come {during}, after {after}");
                        }
                        finally { h.Dispose(); }
                    });
            });

            Group("QU4", "a shot's hole: no history entry, saved", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QU4");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            var (from, dir, _) = ShotLine(h, k, false);
                            int undo = h.Session.Commands.UndoList.Count, redo = h.Session.Commands.RedoList.Count;
                            RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false);
                            SettleShots(h);
                            int n = HoleCount(h, k);
                            Check($"QU4{vt}: no history entry (present: the shot made {n} hole(s))", n > 0 && h.Session.Commands.UndoList.Count == undo && h.Session.Commands.RedoList.Count == redo,
                                  $"undo {undo} -> {h.Session.Commands.UndoList.Count}, redo {redo} -> {h.Session.Commands.RedoList.Count}");
                            var holesBefore = ShotHolesOf(h, k);
                            string path = (string)h.Ok(new { cmd = "scene.save", name = "qu4_" + (panel ? "panel" : "plain"), overwrite = true, thumb = "placeholder", clock = "2026-11-12T00:00:00Z" }, "scene.save")["path"];
                            h.Ok(new { cmd = "scene.load", path }, "scene.load");
                            h.Frames(3);
                            h.Until(() => h.Part.Instance(k, top) != null && h.Part.Busy(k) == ClothBusy.None, 30);
                            h.Rt.ApplyNow();
                            h.Frames(2);
                            var holesAfter = ShotHolesOf(h, k);
                            bool same = holesBefore.Count == holesAfter.Count && holesBefore.All(kv => holesAfter.TryGetValue(kv.Key, out var l) && l.Count == kv.Value.Count &&
                                        l.Zip(kv.Value, (a, b) => a.At.Equals(b.At) && a.R == b.R && a.Seed == b.Seed && a.From == b.From).All(x => x));
                            var row = LookOf(h, k)?.RowOf(Inst(h, k, top)?.Smr);
                            Check($"QU4{vt}: saved: after a save and a load the shot holes are back bit for bit and drawn by the look (present: {holesBefore.Sum(kv => kv.Value.Count)} hole(s))",
                                  same && row != null && row.Holes.Count >= 1, $"renderers {holesBefore.Count} -> {holesAfter.Count}, row {(row == null ? "none" : row.Holes.Count + " holes")}");
                        }
                        finally { h.Dispose(); }
                    });
            });

            Group("QG9", "shot holes are saved, make no history entry and are removed by «Mend all tears»", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG9");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            var (from, dir, _) = ShotLine(h, k, false);
                            int undo = h.Session.Commands.UndoList.Count;
                            RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false);
                            SettleShots(h);
                            int held = BlockOf(h, k).FindLook(top)?.Holes.Count ?? 0;
                            bool noEntry = h.Session.Commands.UndoList.Count == undo;
                            var mend = h.Ops.UndressUntear(k, "clothes:top", TopRenderer, false, ExecuteOptions.From(CommandSource.User));
                            h.Rt.ApplyNow();
                            h.Frames(2);
                            int left = BlockOf(h, k).FindLook(top)?.Holes.Count ?? 0;
                            var row = LookOf(h, k)?.RowOf(Inst(h, k, top)?.Smr);
                            Check($"QG9{vt}: no entry for the shot; «Mend all tears» removes the top's shot holes in one entry and its row goes (present: {held} hole(s) held)",
                                  held > 0 && noEntry && mend.Ok && left == 0 && row == null && h.Session.Commands.UndoList.Count == undo + 1, $"mend {(mend.Ok ? "ok" : mend.Code + ": " + mend.Message)}, holes {held} -> {left}, row {(row == null ? "gone" : "kept")}");
                            h.Session.Commands.Undo();
                            h.Rt.ApplyNow();
                            h.Frames(2);
                            int back = BlockOf(h, k).FindLook(top)?.Holes.Count ?? 0;
                            Check($"QG9{vt}: undo of «Mend all tears» brings the shot holes back", back == held, $"{back} of {held}");
                        }
                        finally { h.Dispose(); }
                    });
            });

            Group("QB4", "a non-cloth garment with shot holes baked: the holes are in the item", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QB4");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            var (f2, d2, _) = ShotLine(h, k, true);
                            var smr = LineCrossings(h, k, f2, d2, RagdollShots.FreeTracer).Select(c => c.Smr).FirstOrDefault(s => s != Inst(h, k, top).Smr);
                            if (!Check($"QB4{vt}: a non-cloth garment on the hip line (present)", smr != null)) return;
                            RagdollShots.For(h.Rt).Fire(f2, d2, f2, 181f, false);
                            SettleShots(h);
                            var row = LookOf(h, k)?.RowOf(smr);
                            if (!Check($"QB4{vt}: {smr.name} holds shot holes on its look copy (present)", row != null && row.Holes.Count >= 1 && row.LookCopy != null && row.Mark == ClothLook.MarkOn, row == null ? "no row" : $"holes {row.Holes.Count}, mark {row.Mark}")) return;
                            int kind = Enumerable.Range(0, 8).FirstOrDefault(i => h.Rt.FindChara(k).Context.Clothes[i] && smr.transform.IsChildOf(h.Rt.FindChara(k).Context.Clothes[i].transform));
                            var mk = h.Ok(new { cmd = "bake.make", key = k, parts = new[] { "clothes" + kind }, hide = false, store = false, name = "qb4" }, "bake.make of the holed garment");
                            string item = (string)mk["items"]?[0];
                            h.Rt.ApplyNow();
                            h.Frames(2);
                            var it = item == null ? null : h.Rt.FindItem(item);
                            var proto = it == null ? null : BakeCache.PrototypeOf(it);
                            var b = proto?.Bake;
                            int ri = b == null ? -1 : b.Renderers.FindIndex(q => q.Node >= 0 && q.Node < b.Nodes.Count && b.Nodes[q.Node].Name == smr.name && q.Mesh >= 0);
                            var rd = ri >= 0 ? b.Renderers[ri] : null;
                            bool same = rd?.Look != null && rd.Look.Holes.Count == row.Holes.Count &&
                                        Enumerable.Range(0, row.Holes.Count).All(i => rd.Look.Holes[i] == new Vector4(row.Holes[i].At.X, row.Holes[i].At.Y, row.Holes[i].At.Z, row.Holes[i].R));
                            Check($"QB4{vt}: the item's renderer record holds {smr.name}'s {row.Holes.Count} shot hole(s) bit for bit (present: holes >= 1)", same,
                                  $"item {(it == null ? "none" : "made")}, record {(rd?.Look == null ? "absent" : rd.Look.Holes.Count + " holes")}");
                        }
                        finally { h.Dispose(); }
                    });
            });
        }
    }

    // ------------------------------------------------------------ QG10, QW5

    /// <summary>One burst: <paramref name="seconds"/> at <paramref name="rate"/> shots a second at the chest of her running ragdoll (dt 1/60); per frame the wall time of the shot (when due) and the frame.</summary>
    static List<double> Burst(Host h, string k, float seconds, float rate, out int fired)
    {
        var frameMs = new List<double>();
        var shots = RagdollShots.For(h.Rt);
        var body = h.Rt.GetPart<RagdollPart>().BodyOf(k);
        var (fwd, _) = Axes(h, k);
        var muzzle = body.Part(RagdollParts.Chest).Rb.worldCenterOfMass + fwd * 6f;
        int frames = Mathf.RoundToInt(seconds * 60f), every = Mathf.Max(1, Mathf.RoundToInt(60f / rate));
        fired = 0;
        for (int f = 0; f < frames; f++)
        {
            var sw = Stopwatch.StartNew();
            if (f % every == 0)
            {
                var aim = body.Part(RagdollParts.Chest).Rb.worldCenterOfMass;
                shots.Fire(muzzle, (aim - muzzle).normalized, muzzle, 181f, false);
                fired++;
            }
            h.App.Frame(Dt);
            frameMs.Add(sw.Elapsed.TotalMilliseconds);
        }
        return frameMs;
    }

    static double Pct(List<double> l, double q)
    {
        var s = l.OrderBy(x => x).ToList();
        return s.Count == 0 ? 0 : s[(int)Math.Min(s.Count - 1, Math.Floor(q * (s.Count - 1)))];
    }

    static void LookR_S5_Burst()
    {
        if (!WantAny("QG10", "QW5")) return;
        using (var pl = new LookPipeline())
        {
            if (!Check("the production URP asset and a graphics device (QG10, QW5)", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
            Group("QG10", "a 3-second burst at 20 shots a second on a running ragdoll: one read a renderer a frame, the frame budget, every hole made, the late ones a frame after", () =>
            {
                foreach (bool panel in Variants)
                    WithShotStatics(() =>
                    {
                        string vt = Vt(panel);
                        var (h, k, top) = ShotTarget(panel, "QG10");
                        if (h == null) return;
                        try
                        {
                            var built = h.Rt.GetPart<RagdollPart>().Build(k, ExecuteOptions.NotRecorded);
                            h.Frames(5);
                            var body = h.Rt.GetPart<RagdollPart>().BodyOf(k);
                            if (!Check($"QG10{vt}: a body", built.Ok && body != null, built.Message ?? "")) return;
                            body.Knock();   // the ragdoll runs: it goes down under the burst
                            var holes = ClothShotHoles.For(h.Rt);
                            holes.ResetNumbers();
                            Burst(h, k, 3f, 20f, out int fired);
                            int settle = SettleShots(h);
                            var frames = holes.Frames.ToList();
                            int over = frames.Count(f => f.Ms > ClothShotHoles.RayMs + f.LongestTest + 1e-6);
                            int readsMax = WetTargets.MostReadsInFrame;
                            Info($"QG10{vt}: {fired} shots, {holes.Shots} reached the garments; crossings {holes.Crossings}, holes made {holes.HolesMade} ({holes.HolesLate} late), tests {holes.Tests} (carried {holes.CarriedTests}, the most frames late {holes.MostFramesLate}), " +
                                 $"refused {holes.Refused}, dropped {holes.Dropped}, edits {holes.Edits}; frames with rays {frames.Count}: ms p50 {F(Pct(frames.Select(f => f.Ms).ToList(), 0.5), 3)}, max {F(frames.Count == 0 ? 0 : frames.Max(f => f.Ms), 3)}, " +
                                 $"the longest test {F(frames.Count == 0 ? 0 : frames.Max(f => f.LongestTest), 3)} ms; reads a frame max {(frames.Count == 0 ? 0 : frames.Max(f => f.Reads))}; settle frames {settle}; {Load()}");
                            Check($"QG10{vt}: one skinned read a renderer a frame (counted: the most reads of one renderer in one frame {readsMax})", readsMax == 1, readsMax.ToString());
                            Check($"QG10{vt}: no frame's garment rays over cloth.shotRayMs ({F(ClothShotHoles.RayMs, 1)} ms) plus its longest test", over == 0, $"{over} of {frames.Count} frames over");
                            var edits = frames.Where(f => f.EditMs > 0).OrderBy(f => f.Frame).ToList();
                            int heavyEdits = edits.Count(f => f.EditMs > 1.0);
                            int longestAt = edits.Count == 0 ? 0 : edits.FindIndex(f => f.EditMs == edits.Max(x => x.EditMs)) + 1;
                            string editText = edits.Count == 0 ? "no edit" : $"frames with an edit {edits.Count}, over 1 ms {heavyEdits}, median {F(Pct(edits.Select(f => f.EditMs).ToList(), 0.5), 3)} ms, " +
                                $"the longest {F(edits.Max(f => f.EditMs), 3)} ms at the burst's edit {longestAt} of {edits.Count}{(longestAt == 1 ? " (the first: the worn keys built)" : "")}";
                            Check($"QG10{vt}: at most 3 of the burst's frames with a block edit over 1 ms (the light path; {editText})", heavyEdits <= 3 && edits.Count > 0, $"{heavyEdits} frame(s) over");
                            // the lead's ruling of 20:0x ((b)): no hit dropped, none refused, each shot's most frames late at most ceil(n / 2) + 1, n = the renderers its bounds test kept
                            var seen = holes.ShotsSeen.ToList();
                            int over2 = seen.Count(s => s.MostLate > (s.Candidates + 1) / 2 + 1);
                            string nText = seen.Count == 0 ? "-" : $"{seen.Min(s => s.Candidates)}-{seen.Max(s => s.Candidates)}";
                            string lateText = string.Join(", ", holes.LateTests.Select((c, i) => $"{i}{(i == holes.LateTests.Count - 1 ? "+" : "")}: {c}").Where((t, i) => holes.LateTests[i] > 0));
                            string perFrame = string.Join(", ", frames.GroupBy(f => f.Tests).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}"));
                            Info($"QG10{vt}: n (renderers a shot's bounds test kept) {nText}; tests by frames late [{lateText}]; frames by tests done [{perFrame}]");
                            Check($"QG10{vt}: every crossing's hole is made, none dropped or refused, each shot's most frames late at most ceil(n / 2) + 1 (n {nText}; present: holes {holes.HolesMade} >= 30)",
                                  holes.HolesMade >= 30 && holes.HolesMade == holes.Crossings && holes.Dropped == 0 && holes.Refused == 0 && over2 == 0 && seen.Count > 0 && holes.Waiting == 0 && holes.PendingHoles == 0,
                                  $"made {holes.HolesMade} of {holes.Crossings}, dropped {holes.Dropped}, refused {holes.Refused}, most frames late {holes.MostFramesLate}, shots over the bound {over2} of {seen.Count}");
                            if (!panel) BurstPairs(h, k);
                        }
                        finally { h.Dispose(); }
                    });
            });

            Group("QW5", "a single shot's garment ray on one character (Editor print; the bar of 10 ms is the player's, T)", () =>
            {
                WithShotStatics(() =>
                {
                    var (h, k, top) = ShotTarget(false, "QW5");
                    if (h == null) return;
                    try
                    {
                        ClothShotHoles.RayMs = 100f;
                        var (from, dir, _) = ShotLine(h, k, false);
                        var holes = ClothShotHoles.For(h.Rt);
                        var ms = new List<double>();
                        var tests = new List<int>();
                        for (int i = 0; i < 15; i++)
                        {
                            RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false);
                            ms.Add(holes.LastShotMs);
                            tests.Add(holes.LastShotTests);
                            h.Frames(2);
                        }
                        Measure($"QW5 Editor: a shot's garment ray through BR-Chan's chest (no ragdoll, a new frame each): median {F(Pct(ms, 0.5), 3)} ms, max {F(ms.Max(), 3)}, first {F(ms[0], 3)}; renderers tested a shot {tests.Min()}-{tests.Max()}; bar 10 ms (the player's, T); {Load()}");
                        Check("QW5: the print ran (present: renderers tested a shot >= 1)", tests.Min() >= 1, string.Join(",", tests));
                    }
                    finally { h.Dispose(); }
                });
            });
        }
    }

    /// <summary>QW10's Editor print: three alternated pairs of a 3-second burst (off, on), each on a body built again and the holes cleared; the frames' p50, p95 and max.</summary>
    static void BurstPairs(Host h, string k)
    {
        var part = h.Rt.GetPart<RagdollPart>();
        for (int pair = 0; pair < 3; pair++)
        {
            string load = Load();
            var res = new List<string>();
            foreach (bool on in new[] { false, true })
            {
                Edit(h, k, b => { foreach (var e in b.Looks) ClothLooks.ClearHoles(e); ClothLooks.PruneAll(b); return null; });
                part.Release(k, false, ExecuteOptions.NotRecorded);
                h.Frames(3);
                part.Build(k, ExecuteOptions.NotRecorded);
                h.Frames(5);
                part.BodyOf(k)?.Knock();
                ClothShotHoles.On = on;
                var holes = ClothShotHoles.For(h.Rt);
                holes.ResetNumbers();
                long reads0 = WetTargets.SharedReads;
                int reveals0 = h.Part.CharaState(k)?.Look?.Reveals ?? 0;
                var ms = Burst(h, k, 3f, 20f, out int fired);
                long reads = WetTargets.SharedReads - reads0;
                var fr = holes.Frames.ToList();
                int reveals = (h.Part.CharaState(k)?.Look?.Reveals ?? 0) - (on ? reveals0 : 0);
                res.Add($"{(on ? "on" : "off")}: frames p50 {F(Pct(ms, 0.5), 3)} ms, p95 {F(Pct(ms, 0.95), 3)}, max {F(ms.Max(), 3)}; garment reads a shot {(fired == 0 ? "-" : F(reads / (double)fired, 2))}, ray ms a frame with rays {(fr.Count == 0 ? "-" : F(fr.Average(f => f.Ms), 3))}, holes {holes.HolesMade}, reveals {(on ? reveals.ToString() : "-")}");
                SettleShots(h);
            }
            Measure($"QW10 Editor pair {pair + 1} ({load}): " + string.Join("; ", res));
        }
        ClothShotHoles.On = true;
    }

    // ------------------------------------------------------------ QW10p: the cost of a hit by parts (report only)

    /// <summary>What one frame (or a hit's frames) cost by parts, ms, and what the look did meanwhile.</summary>
    sealed class HitCost
    {
        public double Fire, Rays, Edit, Follow, Reveal, Rest, Frame;
        // R2b: the rest split (the runtime's Apply, the characters' / items' / post steps, the late parts but the shot part's and a reveal), BeginFrame, the cloth part's LateApply
        public double Begin, RtApply, Steps, LateRest, ClothLate;
        // R2b (23:2x): the derive split of the rows derived (ClothLook.Row.Derive*Ms), the collections in the derives and in the hit's frames, each row's split
        public double DArrays, DTorn, DWeld, DStream, DUpload, DTris;
        public int DCollections, Collections;
        public string DRows = "";
        public long Copies, Streams, Marks, Coverages;
        public int Reveals, Rows, Frames, Capped;
        public double Derive, MasksMs, ReadbackMs;
        // R2b: the wall clock at the frame's start (a paced burst), the masks' refresh of a reveal frame; a hit's own reveal (after its three frames)
        public double At, RevealMasksMs, HitRevealAfter, HitRevealFrame, HitRevealPart, HitRevealMasks;
        public int HitRevealSeen;
        public void Add(HitCost o)
        {
            Fire += o.Fire; Rays += o.Rays; Edit += o.Edit; Follow += o.Follow; Reveal += o.Reveal; Rest += o.Rest; Frame += o.Frame;
            Begin += o.Begin; RtApply += o.RtApply; Steps += o.Steps; LateRest += o.LateRest; ClothLate += o.ClothLate;
            Copies += o.Copies; Streams += o.Streams; Marks += o.Marks; Coverages += o.Coverages; Reveals += o.Reveals; Derive += o.Derive; Frames += o.Frames;
            RevealMasksMs += o.RevealMasksMs;
            DArrays += o.DArrays; DTorn += o.DTorn; DWeld += o.DWeld; DStream += o.DStream; DUpload += o.DUpload; DTris += o.DTris; DCollections += o.DCollections;
            if (o.DRows.Length > 0) DRows += (DRows.Length > 0 ? " " : "") + o.DRows;
            Rows = Math.Max(Rows, o.Rows);
            Capped = Math.Max(Capped, o.Capped);
        }
    }

    /// <summary>
    /// One frame in AppCore.Frame's edit-mode order with its parts timed: the cloth part's Apply first (the block followed: the look's rows, copies, channel 6, marks,
    /// textures), a reveal asked for there (ClothChara.RefreshCoverage, called here so that it is timed alone), the runtime's Apply (the rest: nodes, the ticks), the
    /// characters, items and post, the runtime's LateApply part by part as SceneRuntime.LateApply runs them (the shot-hole part's carried tests and its block edit;
    /// since 322e86fe a shot's held-back reveal comes due in the cloth part's LateApply: in a frame whose look counted a reveal there, that part's time is the reveal).
    /// </summary>
    static HitCost PhasedFrame(Host h, string k, double firedRays = 0)
    {
        var c = new HitCost { Frames = 1 };
        var rt = h.Rt;
        var part = h.Part;
        var holes = ClothShotHoles.Of(rt);
        double edit0 = holes?.Frames.Sum(f => f.EditMs) ?? 0, rays0 = holes?.Frames.Sum(f => f.Ms) ?? 0;
        var look0 = part.CharaState(k)?.Look;
        var derived = new Dictionary<ClothLook.Row, int>();
        if (look0 != null) foreach (var r in look0.Rows) derived[r] = r.Derivations;
        long copies0 = ClothLook.CopiesMade, streams0 = ClothLook.StreamWrites, marks0 = ClothLook.MarkWrites, cov0 = ClothMasks.LookCoverages;
        int reveals0 = look0?.Reveals ?? 0;
        var all = Stopwatch.StartNew();
        var sw = Stopwatch.StartNew();
        rt.BeginFrame(Dt);
        c.Begin = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        part.Apply();
        c.Follow = sw.Elapsed.TotalMilliseconds;
        void Reveal()
        {
            var cs = part.CharaState(k);
            if (cs == null || !cs.CoverageDirty) return;
            sw.Restart();
            cs.RefreshCoverage();
            c.Reveal += sw.Elapsed.TotalMilliseconds;
        }
        Reveal();
        sw.Restart();
        rt.Apply();
        c.RtApply = sw.Elapsed.TotalMilliseconds;
        float fdt = rt.Clock.FrameDt;
        rt.StepCharacters(fdt, false);
        rt.StepItems(fdt);
        rt.RunPost(fdt);
        double rest = sw.Elapsed.TotalMilliseconds;
        c.Steps = rest - c.RtApply;
        // the runtime's LateApply as SceneRuntime.LateApply runs it (the scale, then every part in order), the cloth part's share timed apart
        var lateLook = part.CharaState(k)?.Look;
        int lateReveals0 = lateLook?.Reveals ?? 0;
        double masksBefore = part.CharaState(k)?.Masks?.LastMs ?? -1;
        double clothLate = 0;
        sw.Restart();
        rt.Scale.Enforce();
        foreach (var p in rt.Parts)
        {
            var ps = Stopwatch.StartNew();
            try { p.LateApply(); }
            catch (Exception e) { Info("QW10p: " + p.GetType().Name + ".LateApply threw: " + e.Message); }
            if (ReferenceEquals(p, part)) clothLate = ps.Elapsed.TotalMilliseconds;
        }
        double late = sw.Elapsed.TotalMilliseconds;
        var lookAfter = part.CharaState(k)?.Look;
        bool lateReveal = lookAfter != null && (lookAfter != lateLook ? lookAfter.Reveals > 0 : lookAfter.Reveals > lateReveals0);
        if (lateReveal)
        {
            c.Reveal += clothLate;
            double m = part.CharaState(k)?.Masks?.LastMs ?? -1;
            if (m >= 0 && m != masksBefore) c.RevealMasksMs += m;
        }
        Reveal();
        holes = ClothShotHoles.Of(rt);
        // the shot-hole part records a frame when it ends one with work: its block edit and carried rays are read from its records (the next frame's record holds a
        // frame that ended without a commit; so a frame's edit can show one frame late in this sum, never twice)
        c.Edit = Math.Max(0, (holes?.Frames.Sum(f => f.EditMs) ?? 0) - edit0);
        c.Rays = Math.Max(0, (holes?.Frames.Sum(f => f.Ms) ?? 0) - rays0 - firedRays);   // the rays a shot of this frame ran in Fire are counted with the shot
        c.Rest = rest + Math.Max(0, late - c.Edit - c.Rays - (lateReveal ? clothLate : 0));
        c.LateRest = Math.Max(0, late - c.Edit - c.Rays - (lateReveal ? clothLate : 0));
        c.ClothLate = clothLate;
        c.Frame = all.Elapsed.TotalMilliseconds;
        c.Coverages = ClothMasks.LookCoverages - cov0;
        var look = part.CharaState(k)?.Look;
        c.Capped = look == null ? 0 : look.Rows.Count(r => r.Holes.Count >= ClothLimits.MaxHoles);
        c.Copies = ClothLook.CopiesMade - copies0;
        c.Streams = ClothLook.StreamWrites - streams0;
        c.Marks = ClothLook.MarkWrites - marks0;
        c.Reveals = (look?.Reveals ?? 0) - (look == look0 ? reveals0 : 0);
        c.Rows = look?.Rows.Count ?? 0;
        if (look != null)
            foreach (var r in look.Rows)
                if (!derived.TryGetValue(r, out int d0) || r.Derivations > d0)
                {
                    c.Derive += r.DeriveMs;
                    c.DArrays += r.DeriveArraysMs; c.DTorn += r.DeriveTornMs; c.DWeld += r.DeriveWeldMs; c.DStream += r.DeriveStreamMs; c.DUpload += r.DeriveUploadMs;
                    c.DTris += r.DeriveTrianglesMs; c.DCollections += r.DeriveCollections;
                    c.DRows += (c.DRows.Length > 0 ? " " : "") + $"{r.Key.Renderer} {F(r.DeriveMs, 2)} = {F(r.DeriveArraysMs, 2)} + {F(r.DeriveTornMs, 2)} + {F(r.DeriveWeldMs, 2)} + " +
                              $"{F(r.DeriveStreamMs, 2)} + {F(r.DeriveUploadMs, 2)} + {F(r.DeriveTrianglesMs, 2)}{(r.DeriveCollections > 0 ? $" gc {r.DeriveCollections}" : "")};";
                }
        return c;
    }

    /// <summary>
    /// A shot (its Fire timed, its garment rays from the shot-hole part) and the three frames after it, phase by phase; then (R2b) the frames stepped the same way
    /// (each followed by a 1 ms sleep) until the look counts the shot's own reveal (at most 1.5 s): when it came after the shot and what its frame cost.
    /// </summary>
    static HitCost HitFrames(Host h, string k, Vector3 from, Vector3 dir)
    {
        var c = new HitCost();
        int gcs0 = GC.CollectionCount(0);
        var clock = Stopwatch.StartNew();
        var sw = Stopwatch.StartNew();
        RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false);
        double fire = sw.Elapsed.TotalMilliseconds;
        double rays = ClothShotHoles.Of(h.Rt)?.LastShotMs ?? 0;
        for (int f = 0; f < 3; f++) c.Add(PhasedFrame(h, k, f == 0 ? rays : 0));
        var masks = h.Part.CharaState(k)?.Masks;
        c.MasksMs = masks?.LastMs ?? 0;
        c.ReadbackMs = masks?.ReadbackMs ?? 0;
        c.Fire = Math.Max(0, fire - rays);
        c.Rays += rays;
        c.Frame += fire;
        c.Collections = GC.CollectionCount(0) - gcs0;
        if (c.Reveals == 0)
            while (clock.Elapsed.TotalMilliseconds < 1500)
            {
                System.Threading.Thread.Sleep(1);
                double at = clock.Elapsed.TotalMilliseconds;
                var r = PhasedFrame(h, k);
                if (r.Reveals == 0) continue;
                c.HitRevealSeen = 1;
                c.HitRevealAfter = at;
                c.HitRevealFrame = r.Frame;
                c.HitRevealPart = r.Reveal;
                c.HitRevealMasks = r.RevealMasksMs;
                break;
            }
        return c;
    }

    /// <summary>The unit costs measured alone on the scene's rows: a look copy of each copied mesh, one mark of the materials, a hole texture made and refilled.</summary>
    static string HitProxies(Host h, string k)
    {
        var look = h.Part.CharaState(k)?.Look;
        if (look == null) return "no look";
        var parts = new List<string>();
        var sw = new Stopwatch();
        double copyMs = 0;
        int copied = 0, verts = 0;
        foreach (var r in look.Rows)
        {
            if (!r.LookCopy) continue;
            sw.Restart();
            for (int i = 0; i < 5; i++) { var m = ClothMeshes.Copy(r.LookCopy, false); Object.DestroyImmediate(m); }
            copyMs += sw.Elapsed.TotalMilliseconds / 5;
            copied++;
            verts += r.LookCopy.vertexCount;
        }
        parts.Add($"look copies {copied} ({verts} vertices): {F(copyMs, 3)} ms together (a copy made and destroyed, the mean of 5)");
        parts.Add($"channel 6 derived (each row's last DeriveMs): {string.Join(", ", look.Rows.Select(r => r.Key.Renderer + " " + F(r.DeriveMs, 3)))}");
        var mats = look.Rows.SelectMany(r => r.Smr ? r.Smr.sharedMaterials : Array.Empty<Material>()).Where(m => m && ClothLook.KeywordOf(m).isValid).Distinct().ToList();
        if (mats.Count > 0)
        {
            var tex = new Texture2D(64, 1, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.DontSave };
            try
            {
                int fray = Shader.PropertyToID("_HS2TearFray"), rag = Shader.PropertyToID("_HS2TearRag"), misc = Shader.PropertyToID("_HS2TearMisc"), ht = Shader.PropertyToID("_HS2TearHoleTex");
                var save = mats.Select(m => (f: m.GetVector(fray), r: m.GetVector(rag), x: m.GetVector(misc), t: m.GetTexture(ht))).ToList();
                sw.Restart();
                for (int i = 0; i < 50; i++)
                    for (int j = 0; j < mats.Count; j++)
                    {
                        var m = mats[j];
                        m.SetVector(fray, save[j].f); m.SetVector(rag, save[j].r); m.SetVector(misc, save[j].x); m.SetTexture(ht, tex);
                        var kw = ClothLook.KeywordOf(m);
                        if (!m.IsKeywordEnabled(kw)) m.SetKeyword(kw, true);
                    }
                double markMs = sw.Elapsed.TotalMilliseconds / 50;
                for (int j = 0; j < mats.Count; j++) mats[j].SetTexture(ht, save[j].t);
                parts.Add($"marks of {mats.Count} material(s): {F(markMs, 4)} ms together (three vectors, the texture, the keyword; the mean of 50)");
            }
            finally { Object.DestroyImmediate(tex); }
        }
        var px = new float[4 * 64];
        sw.Restart();
        for (int i = 0; i < 20; i++)
        {
            var t = new Texture2D(64, 1, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.DontSave };
            t.SetPixelData(px, 0);
            t.Apply(false, false);
            Object.DestroyImmediate(t);
        }
        double makeMs = sw.Elapsed.TotalMilliseconds / 20;
        var keep = new Texture2D(64, 1, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.DontSave };
        sw.Restart();
        for (int i = 0; i < 20; i++) { keep.SetPixelData(px, 0); keep.Apply(false, false); }
        double fillMs = sw.Elapsed.TotalMilliseconds / 20;
        Object.DestroyImmediate(keep);
        parts.Add($"a hole texture made and filled {F(makeMs, 4)} ms, refilled {F(fillMs, 4)} ms (the mean of 20); rows {look.Rows.Count}, hole textures held {ClothLook.HoleTexturesNow}");
        return string.Join("; ", parts);
    }

    static string CostText(string label, List<HitCost> l)
    {
        double M(Func<HitCost, double> f) => l.Count == 0 ? 0 : Pct(l.Select(f).ToList(), 0.5);
        return $"{label} (median of {l.Count}): frames {F(M(x => x.Frame), 2)} ms = fire {F(M(x => x.Fire), 2)} + rays {F(M(x => x.Rays), 2)} + block edit {F(M(x => x.Edit), 2)} + " +
               $"the look's follow {F(M(x => x.Follow), 2)} (of it channel 6 derived {F(M(x => x.Derive), 2)}) + reveal {F(M(x => x.Reveal), 2)} + the rest of the frames {F(M(x => x.Rest), 2)}; " +
               $"look copies {M(x => x.Copies):F0}, channel-6 writes {M(x => x.Streams):F0}, mark writes {M(x => x.Marks):F0}, reveals {M(x => x.Reveals):F0}, rows after {M(x => x.Rows):F0}; " +
               $"the masks' last refresh {F(M(x => x.MasksMs), 2)} ms, its readback {F(M(x => x.ReadbackMs), 2)} ms (ClothMasks.LastMs / ReadbackMs after the frames); " +
               $"coverages computed in the three frames {M(x => x.Coverages):F0}; " + HitRevealText(l) + "; " + RoundsText(l);
    }

    /// <summary>(R2b) Every round's frames by part (a shot and its three frames): frame = begin + fire + rays + block edit + follow + reveal + rest, the rest as the
    /// runtime's Apply + the steps + the late parts (the cloth part's LateApply among them, printed), and what is left unattributed.</summary>
    static string RoundsText(List<HitCost> l) =>
        "per round [frame = begin + fire + rays + edit + follow (derive) + reveal + rest (apply / steps / late, of it cloth) | left]: " + string.Join("; ", l.Select((x, i) =>
            $"{i + 1}: {F(x.Frame, 2)} = {F(x.Begin, 2)} + {F(x.Fire, 2)} + {F(x.Rays, 2)} + {F(x.Edit, 2)} + {F(x.Follow, 2)} ({F(x.Derive, 2)}) + {F(x.Reveal, 2)} + {F(x.Rest, 2)} " +
            $"({F(x.RtApply, 2)} / {F(x.Steps, 2)} / {F(x.LateRest, 2)}, {F(x.ClothLate, 2)}) | {F(x.Frame - x.Begin - x.Fire - x.Rays - x.Edit - x.Follow - x.Reveal - x.Rest, 2)}" +
            $"{(x.Derive > 0 ? $" [derive = arrays + torn + weld + stream + upload + triangles: {x.DRows}]" : "")}{(x.Collections > 0 ? $" collections in the frames {x.Collections}" : "")}"));

    /// <summary>(R2b) The shot's own reveal after its three frames: in how many rounds it came within 1.5 s, and the medians of those (when, its frame, its part, the masks' refresh).</summary>
    static string HitRevealText(List<HitCost> l)
    {
        var s = l.Where(x => x.HitRevealSeen > 0).ToList();
        if (s.Count == 0) return $"its reveal: none within 1.5 s in {l.Count} round(s)";
        double M(Func<HitCost, double> f) => Pct(s.Select(f).ToList(), 0.5);
        return $"its reveal (in {s.Count} of {l.Count} rounds, medians): {F(M(x => x.HitRevealAfter), 0)} ms after the shot, its frame {F(M(x => x.HitRevealFrame), 2)} ms, " +
               $"of it the reveal (the cloth part's LateApply) {F(M(x => x.HitRevealPart), 2)} ms, the masks' refresh {F(M(x => x.HitRevealMasks), 2)} ms";
    }

    /// <summary>QW10p's rounds of the control, (a) and (b): one cold and 12 warm (the lead's ruling of 23:2x: the first hit's outliers caught more than twice).</summary>
    const int Rounds = 13;

    static void LookR_S6_Cost()
    {
        if (only == null || !only.Contains("QW10p")) return;   // opt-in: runs only when -only names it
        using (var pl = new LookPipeline())
        {
            if (!Check("the production URP asset and a graphics device (QW10p)", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
            Group("QW10p", "the cost of a hit by parts: (a) the first hit on the garments, (b) a later hit, the option off as control, and the frames of a burst that carry each part (report only)", () =>
            {
                WithShotStatics(() =>
                {
                    var A = new List<HitCost>();
                    var B = new List<HitCost>();
                    var O = new List<HitCost>();
                    string proxies = null;
                    var loads = new List<string>();
                    for (int round = 0; round < Rounds; round++)
                    {
                        loads.Add(Load());
                        foreach (bool on in new[] { false, true })
                        {
                            ClothShotHoles.On = on;
                            ClothShotHoles.RayMs = 100f;   // every test of a shot in its frame: the parts are the shot's
                            var (h, k, top) = ShotTarget(false, "QW10p");
                            if (h == null) return;
                            try
                            {
                                var (from, dir, _) = ShotLine(h, k, false);
                                h.Frames(5);
                                var a = HitFrames(h, k, from, dir);
                                if (!on) { O.Add(a); continue; }
                                A.Add(a);
                                var wait = Stopwatch.StartNew();
                                while (wait.Elapsed.TotalMilliseconds < Math.Max(1100, ClothLook.RefreshMs + 100)) { h.Frames(1); System.Threading.Thread.Sleep(1); }
                                B.Add(HitFrames(h, k, from + Vector3.up * 0.3f, dir));   // 3 cm higher: the same garments, their rows made
                                if (proxies == null) proxies = HitProxies(h, k);
                            }
                            finally { h.Dispose(); }
                        }
                    }
                    Measure("QW10p Editor, the option off (the control): " + CostText("a shot and three frames", O));
                    Measure("QW10p Editor, (a) the first hit on the garments: " + CostText("a shot and three frames", A));
                    Measure("QW10p Editor, (b) a later hit (rows made): " + CostText("a shot and three frames", B));
                    Measure("QW10p Editor, unit costs alone: " + (proxies ?? "-"));
                    Measure("QW10p Editor, the CPU load at each round: " + string.Join("; ", loads));
                    BurstByParts();
                    Check($"QW10p: the measure ran (present: {Rounds} rounds of the option off, (a) and (b))", O.Count == Rounds && A.Count == Rounds && B.Count == Rounds, $"{O.Count} / {A.Count} / {B.Count}");
                });
            });
        }
    }

    /// <summary>Three alternated pairs (off, on) of a 3-second burst at 20 shots a second on her running ragdoll, paced at 60 frames a second, every frame stepped
    /// phase by phase: per part the frames that carry it, its ms there and the frames over 1 ms; every reveal frame (when, what it cost).</summary>
    static void BurstByParts()
    {
        var (h, k, top) = ShotTarget(false, "QW10p");
        if (h == null) return;
        try
        {
            ClothShotHoles.RayMs = 1.0f;
            var part = h.Rt.GetPart<RagdollPart>();
            for (int pair = 0; pair < 3; pair++)
            {
                string load = Load();
                var res = new List<string>();
                foreach (bool on in new[] { false, true })
                {
                    Edit(h, k, b => { foreach (var e in b.Looks) ClothLooks.ClearHoles(e); ClothLooks.PruneAll(b); return null; });
                    part.Release(k, false, ExecuteOptions.NotRecorded);
                    h.Frames(3);
                    part.Build(k, ExecuteOptions.NotRecorded);
                    h.Frames(5);
                    var body = part.BodyOf(k);
                    if (body == null) { res.Add("no body"); continue; }
                    body.Knock();
                    ClothShotHoles.On = on;
                    ClothShotHoles.For(h.Rt).ResetNumbers();
                    var (fwd, _) = Axes(h, k);
                    var muzzle = body.Part(RagdollParts.Chest).Rb.worldCenterOfMass + fwd * 6f;
                    // R2b: paced by the wall clock at 60 frames a second (the shot rule's reveal runs on the wall clock: an unpaced burst of 180 frames lasts about
                    // half a second and never meets its one-second leg), then a tail of RefreshMs + 300 ms without shots for the last reveal
                    var frames = new List<HitCost>();
                    int tailFrames = Mathf.CeilToInt((ClothLook.RefreshMs + 300) * 60f / 1000f);
                    var clock = Stopwatch.StartNew();
                    for (int f = 0; f < 180 + tailFrames; f++)
                    {
                        double due = f * 1000.0 / 60.0;
                        while (clock.Elapsed.TotalMilliseconds < due)
                        {
                            if (due - clock.Elapsed.TotalMilliseconds > 2.0) System.Threading.Thread.Sleep(1);
                            else System.Threading.Thread.SpinWait(64);
                        }
                        double at = clock.Elapsed.TotalMilliseconds;
                        var fire = new HitCost();
                        if (f < 180 && f % 3 == 0)
                        {
                            var sw = Stopwatch.StartNew();
                            var aim = body.Part(RagdollParts.Chest).Rb.worldCenterOfMass;
                            RagdollShots.For(h.Rt).Fire(muzzle, (aim - muzzle).normalized, muzzle, 181f, false);
                            double t = sw.Elapsed.TotalMilliseconds, rays = on ? ClothShotHoles.Of(h.Rt).LastShotMs : 0;
                            fire.Fire = Math.Max(0, t - rays); fire.Rays = rays; fire.Frame = t;
                        }
                        var c = PhasedFrame(h, k, fire.Rays);
                        c.Add(fire);
                        c.At = at;
                        frames.Add(c);
                    }
                    double wall = frames[179].At + frames[179].Frame;
                    SettleShots(h);
                    var burst = frames.Take(180).ToList();
                    string P(string name, Func<HitCost, double> g)
                    {
                        var carry = frames.Where(x => g(x) > 0.05).Select(g).ToList();
                        int over = frames.Count(x => g(x) > 1.0);
                        return $"{name} in {carry.Count} frames (p50 {F(carry.Count == 0 ? 0 : Pct(carry, 0.5), 2)}, p95 {F(carry.Count == 0 ? 0 : Pct(carry, 0.95), 2)}, max {F(carry.Count == 0 ? 0 : carry.Max(), 2)} ms; over 1 ms in {over})";
                    }
                    var tot = burst.Select(x => x.Frame).ToList();
                    var tailTot = frames.Skip(180).Select(x => x.Frame).ToList();
                    int capAt = frames.FindIndex(x => x.Capped > 0);
                    var rv = frames.Select((x, i) => (x, i)).Where(p => p.x.Reveals > 0).ToList();
                    string rvText = rv.Count == 0 ? "none" : string.Join(", ", rv.Select(p =>
                        $"{F(p.x.At, 0)} ms{(p.i >= 180 ? " (tail)" : "")}: frame {F(p.x.Frame, 2)}, reveal {F(p.x.Reveal, 2)}, masks {F(p.x.RevealMasksMs, 2)}{(p.x.Reveals > 1 ? $", {p.x.Reveals} reveals" : "")}{(p.x.Capped > 0 ? $", rows at {ClothLimits.MaxHoles} {p.x.Capped}" : "")}"));
                    string capText = capAt < 0 ? $"no row reached {ClothLimits.MaxHoles} holes" :
                        $"a row reached {ClothLimits.MaxHoles} holes at {F(frames[capAt].At, 0)} ms (frame {capAt}); reveals before it {rv.Count(p => p.i < capAt)}, from it on {rv.Count(p => p.i >= capAt)}";
                    res.Add($"{(on ? "on" : "off")}: the 180 frames took {F(wall, 0)} ms of the clock; frames p50 {F(Pct(tot, 0.5), 3)}, p95 {F(Pct(tot, 0.95), 3)}, max {F(tot.Max(), 3)} ms; " +
                            $"the tail ({tailFrames} frames) max {F(tailTot.Count == 0 ? 0 : tailTot.Max(), 3)} ms; by part over the burst and the tail: " + string.Join(", ", new[]
                    {
                        P("fire", x => x.Fire), P("rays", x => x.Rays), P("block edit", x => x.Edit), P("the look's follow", x => x.Follow), P("reveal", x => x.Reveal), P("the rest", x => x.Rest),
                    }) + $"; look copies {frames.Sum(x => x.Copies)}, channel-6 writes {frames.Sum(x => x.Streams)}, mark writes {frames.Sum(x => x.Marks)}, coverages computed {frames.Sum(x => x.Coverages)}, " +
                       $"reveals {frames.Sum(x => x.Reveals)} in {rv.Count} frame(s) [{rvText}]; {capText}");
                }
                Measure($"QW10p Editor burst pair {pair + 1} ({load}): " + string.Join(" | ", res));
            }
        }
        finally { ClothShotHoles.On = true; h.Dispose(); }
    }

    // ------------------------------------------------------------ QGL: the light path (the lead's ruling of 20:4x)

    /// <summary>The i-th shot of a grid over her chest (5 x 8 points 2 cm apart) from 6 units in front, towards her back.</summary>
    static (Vector3 from, Vector3 dir) GridShot(Host h, string k, int i)
    {
        var (from, dir, _) = ShotLine(h, k, false);
        var (_, right) = Axes(h, k);
        return (from + right * ((i % 5 - 2) * 0.2f) + Vector3.up * ((i / 5 % 8 - 4) * 0.2f), dir);
    }

    /// <summary>The block's `looks` alone as JSON (every entry, every hole).</summary>
    static string LooksJson(CharaCloth b) => new CharaCloth { Looks = b.Looks }.ToJson();

    /// <summary>The shot holes of a garment as bits (at, r, seed), in order.</summary>
    static string ShotBits(Host h, string k, ClothGarmentKey key) =>
        string.Join(";", (BlockOf(h, k).FindLook(key)?.Holes ?? new List<ClothSmallHole>()).Where(x => x.From == ClothSmallHole.FromShot)
            .Select(x => $"{BitConverter.SingleToInt32Bits(x.At.X):x8},{BitConverter.SingleToInt32Bits(x.At.Y):x8},{BitConverter.SingleToInt32Bits(x.At.Z):x8},{BitConverter.SingleToInt32Bits(x.R):x8},{x.Seed}"));

    static int ShotCount(Host h, string k, ClothGarmentKey key) => (BlockOf(h, k).FindLook(key)?.Holes ?? new List<ClothSmallHole>()).Count(x => x.From == ClothSmallHole.FromShot);

    static void LookR_S7_Light()
    {
        if (!WantAny("QGL")) return;
        using (var pl = new LookPipeline())
        {
            if (!Check("the production URP asset and a graphics device (QGL)", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
            Group("QGL", "the light path: the burst's block as the command path's, recorded edits after shots keep them, QN13 pinned, repeatability, the shallow copy", () =>
            {
                bool keep = ClothShotHoles.KeepLog;
                try
                {
                    ClothShotHoles.KeepLog = true;
                    foreach (bool panel in Variants)
                        WithShotStatics(() =>
                        {
                            string vt = Vt(panel);
                            // (a) a burst of 40 shots: the block equals S's Ensure + AddHole in the same order on a copy of the block before (the merges included)
                            var (h, k, top) = ShotTarget(panel, "QGL");
                            if (h == null) return;
                            try
                            {
                                ClothShotHoles.RayMs = 100f;
                                var before = BlockOf(h, k).Clone();
                                var holes = ClothShotHoles.For(h.Rt);
                                holes.ResetNumbers();
                                for (int i = 0; i < 80; i++)   // the grid twice: one renderer passes 64 and merges (the lead's ruling of 21:3x)
                                {
                                    var (from, dir) = GridShot(h, k, i % 40);
                                    RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false);
                                    h.Frames(1);
                                }
                                SettleShots(h);
                                var exp = before.Clone();
                                int logged = 0, merges = 0;
                                var perRenderer = new Dictionary<string, int>(StringComparer.Ordinal);
                                foreach (var (node, key, hole) in holes.Log)
                                {
                                    if (node != k) continue;
                                    var e = ClothLooks.Ensure(exp, key, out _);
                                    ClothLooks.AddHole(e, hole.Clone(), out bool merged);
                                    logged++;
                                    if (merged) merges++;
                                    perRenderer.TryGetValue(key.Renderer, out int c);
                                    perRenderer[key.Renderer] = c + 1;
                                }
                                int most = perRenderer.Count == 0 ? 0 : perRenderer.Values.Max();
                                string got = BlockOf(h, k).ToJson(), want = exp.ToJson();
                                string looks = LooksJson(BlockOf(h, k));
                                string shallow = ClothHolesCommand.ShallowOf(BlockOf(h, k)).ToJson();
                                string path = (string)h.Ok(new { cmd = "scene.save", name = "qgl_" + (panel ? "panel" : "plain"), overwrite = true, thumb = "placeholder", clock = "2026-11-12T00:00:00Z" }, "scene.save")["path"];
                                h.Ok(new { cmd = "scene.load", path }, "scene.load");
                                h.Frames(3);
                                h.Until(() => h.Part.Instance(k, top) != null && h.Part.Busy(k) == ClothBusy.None, 30);
                                h.Rt.ApplyNow();
                                h.Frames(2);
                                bool loaded = LooksJson(BlockOf(h, k)) == looks;
                                Info($"QGL{vt}: {logged} holes in {holes.Edits} edits, {merges} merges; holes a renderer {string.Join(", ", perRenderer.Select(kv => kv.Key + " " + kv.Value))}; the block {got.Length} characters; after a load the looks {(loaded ? "equal" : "differ")}");
                                Check($"QGL{vt}: (a) the burst's block is S's Ensure + AddHole in the same order on a copy of the block before, the merges included, and a save and a load keep its looks (present: {logged} holes, the most on one renderer {most} >= 65, {merges} merges >= 1)",
                                      got == want && loaded && most >= 65 && merges >= 1, (got == want ? "equal" : "differs") + (loaded ? "" : "; the load differs"));
                                if (!panel) Check("QGL: ClothHolesCommand's shallow copy writes the block's own JSON (the fallback of S's ShallowCopy)", shallow == got, shallow == got ? "equal" : "differs");
                            }
                            finally { h.Dispose(); }
                            // (b) recorded edits made after shots keep them, also through undo and redo
                            (h, k, top) = ShotTarget(panel, "QGL");
                            if (h == null) return;
                            try
                            {
                                ClothShotHoles.RayMs = 100f;
                                var user = ExecuteOptions.From(CommandSource.User);
                                for (int i = 0; i < 3; i++) { var (from, dir) = GridShot(h, k, i * 7); RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false); h.Frames(1); }
                                SettleShots(h);
                                string s0 = ShotBits(h, k, top);
                                var steps = new List<string>();
                                bool Same(string what) { bool ok = ShotBits(h, k, top) == s0; steps.Add(what + (ok ? " kept" : " CHANGED")); return ok; }
                                var look = h.Ops.UndressLook(k, "clothes:top", TopRenderer, Newtonsoft.Json.Linq.JObject.FromObject(new { frayWidth = 0.2 }), null, user);
                                h.Rt.ApplyNow(); h.Frames(1);
                                bool ok1 = look.Ok && Same("«Tear look»");
                                h.Session.Commands.Undo(); h.Rt.ApplyNow(); h.Frames(1); ok1 &= Same("its undo");
                                h.Session.Commands.Redo(); h.Rt.ApplyNow(); h.Frames(1); ok1 &= Same("its redo");
                                var qt = Wait(h, h.Ops.UndressQuickTear(k, "clothes:top", TopRenderer, 7301u, false, user), "«Quick tear»");
                                h.Rt.ApplyNow(); h.Frames(2);
                                bool ok2 = qt.ErrorCode == null && (Inst(h, k, top)?.TearOperations ?? 0) > 0 && Same("«Quick tear»");
                                h.Session.Commands.Undo(); h.Rt.ApplyNow(); h.Frames(2); ok2 &= Same("its undo");
                                h.Session.Commands.Redo(); h.Rt.ApplyNow(); h.Frames(2); ok2 &= Same("its redo");
                                Check($"QGL{vt}: (b) a «Tear look» value and a «Quick tear» made after shots keep the shot holes, through undo and redo (present: {ShotCount(h, k, top)} shot holes, the tear's operations {Inst(h, k, top)?.TearOperations ?? 0})",
                                      ok1 && ok2 && s0.Length > 0, string.Join(", ", steps) + (look.Ok ? "" : "; look: " + look.Message) + (qt.ErrorCode == null ? "" : "; tear: " + qt.ErrorCode));
                            }
                            finally { h.Dispose(); }
                        });
                    WithShotStatics(() =>
                    {
                        // QN13 pinned: an undo of a «Quick tear» older than the shots drops them; a redo does not bring them back
                        var (h, k, top) = ShotTarget(false, "QGL");
                        if (h == null) return;
                        try
                        {
                            ClothShotHoles.RayMs = 100f;
                            var user = ExecuteOptions.From(CommandSource.User);
                            var qt = Wait(h, h.Ops.UndressQuickTear(k, "clothes:top", TopRenderer, 7301u, false, user), "«Quick tear»");
                            h.Rt.ApplyNow(); h.Frames(2);
                            int ops = Inst(h, k, top)?.TearOperations ?? 0;
                            for (int i = 0; i < 3; i++) { var (from, dir) = GridShot(h, k, i * 7); RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false); h.Frames(1); }
                            SettleShots(h);
                            int shots = ShotCount(h, k, top);
                            h.Session.Commands.Undo(); h.Rt.ApplyNow(); h.Frames(2);
                            int afterUndo = ShotCount(h, k, top), opsUndo = Inst(h, k, top)?.TearOperations ?? 0;
                            h.Session.Commands.Redo(); h.Rt.ApplyNow(); h.Frames(2);
                            int afterRedo = ShotCount(h, k, top), opsRedo = Inst(h, k, top)?.TearOperations ?? 0;
                            Check($"QGL: QN13 pinned: an undo of a «Quick tear» older than the shots drops their holes and the drape goes back; a redo brings the tear back, not the holes (present: {shots} shot holes, {ops} operations)",
                                  qt.ErrorCode == null && ops > 0 && shots > 0 && afterUndo == 0 && opsUndo == 0 && afterRedo == 0 && opsRedo == ops,
                                  $"holes {shots} -> {afterUndo} -> {afterRedo}; operations {ops} -> {opsUndo} -> {opsRedo}");
                        }
                        finally { h.Dispose(); }
                    });
                    WithShotStatics(() =>
                    {
                        // (e) two fresh hosts, the same 10 shots: the same holes, seeds and merges
                        var texts = new List<string>();
                        for (int run = 0; run < 2; run++)
                        {
                            var (h, k, top) = ShotTarget(false, "QGL");
                            if (h == null) return;
                            try
                            {
                                ClothShotHoles.RayMs = 100f;
                                for (int i = 0; i < 10; i++) { var (from, dir) = GridShot(h, k, i * 3); RagdollShots.For(h.Rt).Fire(from, dir, from, 181f, false); h.Frames(1); }
                                SettleShots(h);
                                texts.Add(LooksJson(BlockOf(h, k)));
                            }
                            finally { h.Dispose(); }
                        }
                        Check($"QGL: (e) two fresh hosts give the same looks for the same 10 shots (present: {texts[0].Length} characters)", texts.Count == 2 && texts[0] == texts[1] && texts[0].Length > 20,
                              texts.Count == 2 && texts[0] == texts[1] ? "equal" : "differ");
                    });
                }
                finally { ClothShotHoles.KeepLog = keep; }
            });
        }
    }
}
