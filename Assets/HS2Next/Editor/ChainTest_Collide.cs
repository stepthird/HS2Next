// ChainTest, collisions on the targets (spec 8.2, 8.3): a particle placed under BR-Chan's top is pushed out within one frame (IG1), one placed deeper than
// 0.05 is left and counted (IG8), the layers (IG3), a taken-off garment is no surface (IG4), an accessory's collider keeps a strand out (IC6).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public static partial class ChainTest
{
    /// <summary>The skinned body's distance and outward normal at world points (the first field that answers).</summary>
    static bool BodyAt(ClothChara cc, float3 x, out float d, out float3 n)
    {
        d = float.NaN; n = float3.zero;
        foreach (var f in cc.ChainBodyFields)
        {
            var pts = new NativeArray<float3>(1, Allocator.TempJob); var nodes = new NativeArray<int>(1, Allocator.TempJob);
            var dd = new NativeArray<float>(1, Allocator.TempJob); var nn = new NativeArray<float3>(1, Allocator.TempJob);
            var mm = new NativeArray<float3>(1, Allocator.TempJob); var ok = new NativeArray<byte>(1, Allocator.TempJob);
            try
            {
                pts[0] = x; nodes[0] = -1;
                f.Query(pts, nodes, dd, nn, mm, ok, true);
                if (ok[0] != 0) { d = dd[0]; n = nn[0]; return true; }
            }
            finally { pts.Dispose(); nodes.Dispose(); dd.Dispose(); nn.Dispose(); mm.Dispose(); ok.Dispose(); }
        }
        return false;
    }

    /// <summary>
    /// A strand leaf k and a place for it under a garment: over the garment's vertices v (every third) whose body distance d_v leaves room (d_v >= depth +
    /// 0.04), the point q = v - n depth (n the body's outward normal at v); the leaf whose parent j is within its segment length of q (|q - x_j| <= l: the
    /// one-sided length leaves it there), nearest that length; the place is q itself (the lead's ruling of 16:4x). Out: q, v, n, k and q's side against v.
    /// </summary>
    static bool LeafUnderGarment(ClothChara cc, ChainInstance ch, SkinnedMeshRenderer garment, float depth, out float3 place, out float3 vertex, out float3 normal, out int leaf, out float side, out int vertexIndex)
    {
        place = vertex = normal = float3.zero; leaf = -1; side = 0f; vertexIndex = -1;
        var slot = cc.Surfaces?.Slots().FirstOrDefault(x => x.smr == garment);
        if (slot == null || slot.Value.smr == null) return false;
        var leaves = ch.Strands.Select(x => x.Particles[x.Particles.Length - 1]).ToList();
        int nv = garment.sharedMesh.vertexCount;
        double best = double.MaxValue;
        for (int i = 0; i < nv; i += 3)
        {
            float3 v = cc.Surfaces.Surface.Position(slot.Value.slot, i);
            bool nearAny = false;
            foreach (int k in leaves) { int j = ch.ParentOf(k); if (j >= 0 && math.distance(ch.State.X[j], v) < ch.State.Len[k] + 0.3f) { nearAny = true; break; } }
            if (!nearAny || !BodyAt(cc, v, out float d, out float3 n) || d < depth + 0.04f) continue;
            float3 q = v - n * depth;
            foreach (int k in leaves)
            {
                int j = ch.ParentOf(k);
                if (j < 0 || ch.State.Len[k] < 1e-3f) continue;
                // K5: a segment shorter than max(r + gap, deep) takes no garment contacts (riding under r): such a leaf is not this test's subject
                if (ch.State.Len[k] < Math.Max(ch.State.Radius[k] + ChainSettings.Defaults.GarmentGap, ChainSettings.Defaults.GarmentDeep)) continue;
                double dq = math.distance(q, ch.State.X[j]);
                if (dq > ch.State.Len[k]) continue;
                double miss = ch.State.Len[k] - dq;
                if (miss < best) { best = miss; vertex = v; vertexIndex = i; normal = n; leaf = k; place = q; }
            }
        }
        if (leaf < 0) return false;
        side = math.dot(place - vertex, normal);
        return true;
    }

    /// <summary>A mesh vertex skinned by hand now: the sum of its (up to 4) weights times bone.localToWorld x bindpose, applied to the vertex.</summary>
    static float3 SkinByHand(Mesh mesh, Transform[] bones, int i)
    {
        var w = mesh.boneWeights[i];
        var bind = mesh.bindposes;
        Vector3 x = mesh.vertices[i];
        Vector3 sum = Vector3.zero;
        void Add(int b, float wt) { if (wt > 0f && b < bones.Length && bones[b]) sum += wt * (bones[b].localToWorldMatrix * bind[b]).MultiplyPoint3x4(x); }
        Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
        return sum;
    }

    static void Headless_F_Collide()
    {
        var h = NewHost();
        try
        {
            var br = BrChan(h);
            Idle(h, br);
            string hair = ClothPartKeys.Canonical("hair:back");
            HairUse(h, br, hair);
            var cc = Chara(h, br);
            var ch = Inst(h, br, hair);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (cc != null && cc.ChainBody != "field" && sw.Elapsed.TotalSeconds < 120) { h.Frames(1); System.Threading.Thread.Sleep(1); }
            h.Frames(30);
            string topName = h.Part.Worn(br)?.FirstOrDefault(p => ClothPartKeys.Same(p.Part, "clothes:top"))?.Renderers.OrderByDescending(x => x.Vertices).FirstOrDefault()?.Renderer;
            var top = topName == null ? null : h.Rt.FindChara(br).Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(x => x.name == topName);
            Info($"body {cc?.ChainBody}; garments {cc?.Surfaces?.Count ?? 0}: {string.Join(", ", cc?.Surfaces?.Slots().Select(s => s.part + "/" + s.smr.name + "#" + s.slot) ?? new string[0])}; the top {top?.name}");

            foreach (bool deep in new[] { false, true })
            {
                Group(deep ? "IG8" : "IG1", deep ? "a particle that begins a substep more than 0.05 inside a garment is left there and counted (a target-free strand: only the length and the contacts act)"
                                                 : "a hair particle placed under BR-Chan's top ends outside it within one frame and is not counted (a target-free strand)", () =>
                {
                    if (ch == null || top == null) { Check("the back hair's instance and the top", false); return; }
                    // the strand free of its target: shape 0, no force, no sag, lateral off; the cone opened by a painted 180 degrees on every chain
                    EditBlock(h, br, b =>
                    {
                        var e = b.Chains.First(x => ClothPartKeys.Same(x.Part, hair));
                        // radius 0.1 (the lead's 19:1x): the leaf's own radius 0.18 put it inside the body's contact distance under the top; at 0.018 only the garment rule acts
                        e.Values = ClothValueSet.From(new Newtonsoft.Json.Linq.JObject { ["shape"] = 0, ["gravity"] = 0, ["sag"] = 0, ["lateral"] = 0, ["radius"] = 0.1 });
                        return null;
                    });
                    foreach (var c in ch.Chains) PaintChain(h, br, hair, c.RootName, c.ParticleCount, ClothPaintedChain.AngleName, 180);
                    h.Frames(30);
                    float depth = deep ? 0.08f : 0.025f;
                    // the lead's ruling of 16:0x: every vertex of the surface skinned for one frame before the pick (the product's culled skinning keeps far
                    // vertices at older places), then the product's setting again; the picked vertex checked against its skinning by hand now
                    var surf = cc.Surfaces.Surface;
                    var topSlot = cc.Surfaces.Slots().First(y => y.smr == top).slot;
                    var topMesh = cc.Surfaces.MeshOf(top);
                    var stale = Enumerable.Range(0, topMesh.vertexCount).Select(i => surf.Position(topSlot, i)).ToArray();
                    bool nearOnly = surf.SkinNearOnly;
                    surf.SkinNearOnly = false;
                    h.Frames(1);
                    bool picked = LeafUnderGarment(cc, ch, top, depth, out var at, out var v, out var n, out int k, out float side0, out int vi);
                    surf.SkinNearOnly = nearOnly;
                    if (!picked || side0 >= 0f)
                    { Check("a strand leaf that can be placed under the top", false, $"leaf {k}, side {side0}"); return; }
                    double vsHand = math.distance(v, SkinByHand(topMesh, top.bones, vi));
                    double vsStale = math.distance(v, stale[vi]);
                    Info($"the picked vertex {vi}: against its skinning by hand {G(vsHand)} (<= 1e-4); against the culled path's place before the full frame {G(vsStale)} (> 0.01 would have misled the pick)");
                    if (!(vsHand <= 1e-4)) { Check($"the picked vertex is the frame's ({G(vsHand)} <= 1e-4)", false); return; }
                    var x = ch.State.X; var p = ch.State.P; var vel = ch.State.V;
                    x[k] = at; p[k] = at; vel[k] = float3.zero;
                    ch.State.Wake();
                    // a diagnostic (printed, not judged): the kernel's garment contact at the placed point on the last frame's surface
                    {
                        var view = cc.Surfaces.Surface.View;
                        ulong mask = cc.Surfaces.MaskFor(ch, ch.BoneSet);
                        var cand = new NativeArray<int>(256, Allocator.Temp); var cdist = new NativeArray<float>(256, Allocator.Temp);
                        int nc = GarmentSurface.Broadphase(view, at, ch.State.Radius[k] + 0.06f, mask, cand, cdist, 0, 256);
                        bool left = false; int contacts = 0;
                        float3 xo = GarmentSurface.Contact(view, at, at, cand, 0, nc, ch.State.Radius[k] + 0.01f, 0.05f, 0f, 0f, 0f, ref left, ref contacts);
                        Info($"diagnostic: leaf {k} (parent {ch.ParentOf(k)}, radius {G(ch.State.Radius[k])}), mask 0x{mask:X} (the top's slot {topSlot}), candidates {nc}, the kernel's contact moves the point {G(math.distance(xo, at))} (contacts {contacts}, left inside {left}); |x - a| before {G(math.distance(at, ch.State.A[k]))}; the mode {ch.ModeOf(ch.ChainOf(k))}");
                        cand.Dispose(); cdist.Dispose();
                    }
                    h.Frames(1);
                    Info($"diagnostic after the frame: |x - a| {G(math.distance(ch.State.X[k], ch.State.A[k]))}, flags {ch.State.ChainFlags[k]}, carries {ch.Carries}, asleep {ch.Asleep}");
                    float side = math.dot(ch.State.X[k] - v, n);
                    double stayed = math.distance(ch.State.X[k], at);
                    var inside = ch.InsideGarmentParticles();
                    int tris = cc.Surfaces?.Surface.ActiveTriangles ?? 0;
                    if (!deep)
                        Check($"placed {F(-side0, 3)} under the top: after one frame on its outer side (side {F(side, 4)} >= -1e-3) and not counted (present: the garments' triangles {tris} > 0)",
                              side0 > -0.05f && side >= -1e-3 && !inside.Contains(k) && tris > 0, $"particle {k}, counted {inside.Count}");
                    else
                        Check($"placed {F(-side0, 3)} (> 0.05) under the top: left where it was ({G(stayed)} <= 1e-3, side {F(side, 4)}) and counted in insideGarment (present: the shallow case is pushed out, IG1)",
                              side0 < -0.05f && stayed <= 1e-3 && inside.Contains(k), $"particle {k}, counted {inside.Count}");
                    // the strand's values and paint back
                    EditBlock(h, br, b => { var e = b.Chains.First(y => ClothPartKeys.Same(y.Part, hair)); e.Values = new ClothValueSet(); ClothEdits.ClearPaint(e); return null; });
                    h.Frames(30);
                });
            }

            Group("IG4", "a taken-off garment is no surface", () =>
            {
                if (top == null) { Check("the top", false); return; }
                bool before = cc.Surfaces?.Slots().Any(s => s.smr == top) ?? false;
                h.Ok(new { cmd = "chara.clothes", key = br, states = new { top = 2 } }, "the top off");
                h.Frames(3);
                bool after = cc.Surfaces?.Slots().Any(s => s.smr == top) ?? false;
                h.Ok(new { cmd = "chara.clothes", key = br, states = new { top = 0 } }, "the top on");
                h.Frames(3);
                bool again = cc.Surfaces?.Slots().Any(s => s.smr == top) ?? false;
                Check("the top is a surface while worn, not while taken off, again when worn", before && !after && again, $"{before} / {after} / {again}");
            });
        }
        finally { h.Dispose(); }

        Group("IG3", "layers: the pleated skirt's chains meet the inner bottom, not the top; the back hair meets both", () =>
        {
            var h2 = NewHost();
            try
            {
                var k = ChainRich(h2);
                Idle(h2, k);
                string skirt = ClothPartKeys.Canonical("clothes:bottom"), hair = ClothPartKeys.Canonical("hair:back");
                HairUse(h2, k, skirt); HairUse(h2, k, hair);
                h2.Frames(5);
                var cc = Chara(h2, k);
                var s = Inst(h2, k, skirt); var a = Inst(h2, k, hair);
                var slots = cc?.Surfaces?.Slots() ?? new List<(string, SkinnedMeshRenderer, int)>();
                ulong ms = s != null ? cc.Surfaces.MaskFor(s, s.BoneSet) : 0, ma = a != null ? cc.Surfaces.MaskFor(a, a.BoneSet) : 0;
                string Names(ulong m) => string.Join(", ", slots.Where(x => (m & (1UL << x.Item3)) != 0).Select(x => x.Item1 + "/" + x.Item2.name));
                Info($"garments: {string.Join(", ", slots.Select(x => x.Item1 + "/" + x.Item2.name + "#" + x.Item3))}; the skirt meets [{Names(ms)}]; the hair meets [{Names(ma)}]");
                bool skirtInner = slots.Any(x => ClothValues.DefaultLayer(x.Item1) == 0 && (ms & (1UL << x.Item3)) != 0);
                bool skirtNoOuter = !slots.Any(x => ClothValues.DefaultLayer(x.Item1) >= 1 && (ms & (1UL << x.Item3)) != 0);
                bool hairTop = slots.Any(x => ClothPartKeys.Same(x.Item1, "clothes:top") && (ma & (1UL << x.Item3)) != 0);
                Check("the skirt meets a layer-0 garment and no layer-1 one; the hair meets the top", skirtInner && skirtNoOuter && hairTop, $"{skirtInner} {skirtNoOuter} {hairTop}");
            }
            finally { h2.Dispose(); }
        });
    }
}
