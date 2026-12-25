// ChainTest IG6 (spec 8.2, IN13; a test-only follow-up to R-B, the lead's ruling of 16:0x): 7.3a's small holes are drawn, not cut, so a strand rests on
// them (the garment named in hair.shaderHoles); a 7.3 hole is cut into the drape's copy, the surface the chains meet, so a strand goes through. BR-Chan's
// top as a still drape, settled; the back hair under hair physics with one strand free of its target (IG1's values); a leaf placed 0.025 under the top
// at the hole's centre (the vertex picked on freshly skinned positions, IG1's rule).
using System;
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
    static void Headless_G_Tear()
    {
        Group("IG6", "a 7.3a small hole does not let a strand through (hair.shaderHoles names the garment); a 7.3 hole does (the cut copy is the surface)", () =>
        {
            var h = NewHost();
            try
            {
                var br = BrChan(h);
                Idle(h, br);
                string hair = ClothPartKeys.Canonical("hair:back"), topPart = ClothPartKeys.Canonical("clothes:top");
                HairUse(h, br, hair);
                var cc = Chara(h, br);
                WaitField(h, cc);
                h.Frames(10);
                var ch = Inst(h, br, hair);
                string topName = h.Part.Worn(br)?.FirstOrDefault(p => ClothPartKeys.Same(p.Part, topPart))?.Renderers.OrderByDescending(x => x.Vertices).FirstOrDefault()?.Renderer;
                var top = topName == null ? null : h.Rt.FindChara(br).Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(x => x.name == topName);
                if (ch == null || top == null || cc?.Surfaces == null) { Check("the back hair's instance, the top and the surfaces", false); return; }
                // the top as a still drape, settled (IG2's way)
                var w = h.Part.Worn(br).First(p => ClothPartKeys.Same(p.Part, topPart)).Renderers.First(x => x.Renderer == top.name);
                EditBlock(h, br, b => ClothEdits.Use(b, w.Key, ClothPartEntry.ModeStill, null, out string why) == null ? why : null);
                var run = h.Part.Settle(br, new[] { w.Key }, 200, ExecuteOptions.NotRecorded);
                for (int f = 0; !run.Done && f < 20000; f++) h.Frames(1);
                h.Frames(3);
                // the strand free of its target (IG1's values)
                EditBlock(h, br, b =>
                {
                    var e = b.Chains.First(x => ClothPartKeys.Same(x.Part, hair));
                    // radius 0.1 (the lead's 19:1x): at the leaf's own 0.18 the body's contact took it under the top; at 0.018 only the garment rule acts
                    e.Values = ClothValueSet.From(new JObject { ["shape"] = 0, ["gravity"] = 0, ["sag"] = 0, ["lateral"] = 0, ["radius"] = 0.1 });
                    return null;
                });
                foreach (var c in ch.Chains) PaintChain(h, br, hair, c.RootName, c.ParticleCount, ClothPaintedChain.AngleName, 180);
                h.Frames(30);

                // a leaf 0.025 under the top, picked on freshly skinned positions (the lead's 16:0x rule for IG1)
                bool Pick(out float3 at, out float3 v, out float3 n, out int k, out float side)
                {
                    var surf = cc.Surfaces.Surface;
                    bool nearOnly = surf.SkinNearOnly;
                    surf.SkinNearOnly = false;
                    h.Frames(1);
                    bool ok = LeafUnderGarment(cc, ch, top, 0.025f, out at, out v, out n, out k, out side, out _);
                    surf.SkinNearOnly = nearOnly;
                    return ok && side < 0f;
                }
                // one frame from the placed leaf: its side against the vertex's plane after, and whether it is counted
                (float side, bool counted) Place1(float3 at, float3 v, float3 n, int k)
                {
                    var x = ch.State.X; var p = ch.State.P; var vel = ch.State.V;
                    x[k] = at; p[k] = at; vel[k] = float3.zero;
                    ch.State.Wake();
                    h.Frames(1);
                    return (math.dot(ch.State.X[k] - v, n), ch.InsideGarmentParticles().Contains(k));
                }

                if (!Pick(out var at, out var v, out var n, out int leaf, out float side0)) { Check("a strand leaf that can be placed under the top", false); return; }
                // 7.3a: a small hole of radius 0.05 drawn at the vertex (cloth.holes); the leaf rests on the surface (pushed out)
                h.Ok(new { cmd = "cloth.holes", key = br, part = topPart, renderer = top.name, add = new[] { new { at = new[] { v.x, v.y, v.z }, radius = 0.05f } } }, "cloth.holes (a small hole)");
                h.Frames(2);
                bool named = cc.Surfaces.ShaderHoles.Contains(top.name);
                int trisBefore = cc.Surfaces.Surface.ActiveTriangles;
                if (!Pick(out at, out v, out n, out leaf, out side0)) { Check("a strand leaf that can be placed under the top (7.3a)", false); return; }
                var drawn = Place1(at, v, n, leaf);
                h.Ok(new { cmd = "cloth.holes", key = br, part = topPart, renderer = top.name, clear = true }, "cloth.holes clear");
                h.Frames(30);

                // 7.3: a hole of radius 0.2 cut at a vertex under which a leaf can be placed
                if (!Pick(out at, out v, out n, out leaf, out side0)) { Check("a strand leaf that can be placed under the top (7.3)", false); return; }
                var meshBefore = cc.Surfaces.MeshOf(top);
                int vertsBefore = meshBefore ? meshBefore.vertexCount : -1;
                var cut = h.Call(new { cmd = "cloth.cut", key = br, part = topPart, renderer = top.name, kind = "hole", at = new[] { v.x, v.y, v.z }, radius = 0.2f });
                Info("cloth.cut: " + Short(cut?.ToString(Newtonsoft.Json.Formatting.None)));
                for (int f = 0; f < 3000; f++)
                {
                    h.Frames(1);
                    var m = cc.Surfaces.MeshOf(top);
                    if (m && m.vertexCount != vertsBefore) break;
                }
                h.Frames(30);
                var meshAfter = cc.Surfaces.MeshOf(top);
                bool cutCopy = meshAfter && meshAfter == top.sharedMesh && meshAfter.vertexCount != vertsBefore;
                // the leaf at the hole's centre, 0.025 under where the top was (the vertex's plane before the cut)
                var through = Place1(at, v, n, leaf);
                Info($"7.3a: the leaf placed {F(-side0, 3)} under, after one frame side {F(drawn.side, 4)}, counted {drawn.counted}, the garment named {named} (its triangles {trisBefore}); "
                     + $"7.3: the surface's mesh the cut copy {cutCopy} ({vertsBefore} -> {(meshAfter ? meshAfter.vertexCount : -1)} vertices), the leaf after one frame side {F(through.side, 4)}");
                Check($"7.3a: the small hole is drawn, not cut: the leaf rests on the top (side {F(drawn.side, 4)} >= -1e-3, not counted) and hair.shaderHoles names {top.name} ({named}); "
                      + $"7.3: the cut copy is the surface ({cutCopy}) and the leaf goes through the hole (side {F(through.side, 4)} < -0.01, not pushed out)",
                      named && drawn.side >= -1e-3 && !drawn.counted && cutCopy && through.side < -0.01f, "");
            }
            finally { h.Dispose(); }
        });
    }
}
