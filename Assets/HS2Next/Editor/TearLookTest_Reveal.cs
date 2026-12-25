// TearLookTest.render, R's QL8 (17.2): the reveal on the masked outfit, drawn (graphics: the coverage textures are made). Both
// variants (the plain use at the origin; the panel's «Make cloth» at (0, 10, 0)); numbers only, nothing viewed.
//   QL8  a heavy set and four small holes on the masked outfit's top: in coverage the look's clause reveals more of the body than with the look off, which runs
//        7.2's path (the clause not called); in game a revealed copy of the game's mask is on the body with the look on, and the game's own texture with it off
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class UndressTest
{
    static void LookR_A3_Reveal()
    {
        Group("QL8", "the reveal (11), drawn: a heavy set and four small holes on the masked outfit's top; coverage: the look's clause reveals more than the look off (7.2's path, the clause not called); game: a revealed copy of the game's mask on the body with the look on, the game's own texture with it off (present: revealed > 0)", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!pl.Ok) { Check("QL8: the production URP asset and a graphics device", false, SystemInfo.graphicsDeviceType.ToString()); return; }
                if (!MarkDeclared) { Check("QL8: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, true, KindsFrom(4), MaskedTop);
                    try
                    {
                        if (keys == null) continue;
                        var key = keys[0];
                        var user = ExecuteOptions.From(CommandSource.User);
                        var dmg = Wait(h, h.Ops.UndressDamage(br, key.Part, key.Renderer, 0.85f, 7308u, false, user), "cloth.damage 0.85");
                        var inst = Inst(h, br, key);
                        var sp = inst.SourcePositions;
                        int holes0 = BlockOf(h, br).FindLook(key)?.Holes.Count ?? 0;   // the heavy set's own small holes (the lead's 22:3x ruling: holes after = before + 4)
                        int holes = AddHoles(h, br, key, Enumerable.Range(1, 4).Select(i => ((Vector3)sp[i * sp.Length / 5], 0.05f)));
                        h.Frames(3);
                        var c = h.Part.CharaState(br);
                        // coverage (WalkScene set every switch to coverage): the look on, off, on again
                        long l0 = ClothMasks.LookCoverages;
                        c.CoverageDirty = true; h.Frames(2);
                        var on = h.Part.Coverage(br).Upper;
                        long l1 = ClothMasks.LookCoverages;
                        LookValues(h, br, key, new { look = false });
                        c.CoverageDirty = true; h.Frames(2);
                        var off = h.Part.Coverage(br).Upper;
                        long l2 = ClothMasks.LookCoverages;
                        LookValues(h, br, key, new { look = true });
                        h.Frames(2);
                        Info($"QL8{vt}: the heavy set {(dmg.ErrorCode ?? "made")} (operations {Inst(h, br, key)?.TearOperations}), small holes {holes0} + 4 = {holes}; coverage upper: look on {on.State} revealed {on.Revealed} of {on.Vertices}, texels {on.Texels}; look off revealed {off.Revealed}, texels {off.Texels}; the clause ran {l1 - l0} / {l2 - l1} times");
                        Check($"QL8{vt}: coverage: the look's clause reveals more than the look off ({on.Revealed} > {off.Revealed} vertices; texels {on.Texels} / {off.Texels}), and the look off runs 7.2's path (the clause ran {l2 - l1} times) (present: revealed {on.Revealed} > 0)",
                              dmg.ErrorCode == null && holes == holes0 + 4 && on.Vertices > 0 && on.Revealed > off.Revealed && on.Texels > 0 && l1 > l0 && l2 == l1, $"{dmg.ErrorCode} {dmg.Error}");
                        // game: the three switches at game; the look on: a revealed copy of the game's mask on the body; the look off: the game's own texture back
                        Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Game, ClothMaskSet.Game, ClothMaskSet.Game, out bool _));
                        h.Frames(3);
                        c = h.Part.CharaState(br);
                        var m = c?.Masks;
                        var body = h.Rt.FindChara(br).Context.BodyRenderer;
                        var bodyMat = body ? body.sharedMaterials.FirstOrDefault(x => x && x.HasProperty("_AlphaMask")) : null;
                        var own = m?.TextureOf(ClothMaskSet.UpperName);
                        var game = m?.GameTextureOf(ClothMaskSet.UpperName);
                        int rev = m != null ? m.Coverage.Upper.Revealed : -1;
                        bool onBody = own && bodyMat && bodyMat.GetTexture("_AlphaMask") == own;
                        Check($"QL8{vt}: game: a revealed copy of the game's mask is on the body with the look on (present: the body's upper column revealed {rev} > 0; the body's _AlphaMask is the copy {onBody})",
                              m != null && rev > 0 && onBody && game && game != own, $"masks {(m == null ? "none" : "made")}, revealed {rev}, copy on the body {onBody}");
                        LookValues(h, br, key, new { look = false });
                        h.Frames(3);
                        bool back = bodyMat && game && bodyMat.GetTexture("_AlphaMask") == game && h.Part.CharaState(br)?.Masks == null;
                        Check($"QL8{vt}: game: with the look off the body shows the game's own mask again and no masks object is held (7.2)", back,
                              $"body's _AlphaMask {(bodyMat ? bodyMat.GetTexture("_AlphaMask")?.name : "-")}, masks {(h.Part.CharaState(br)?.Masks == null ? "none" : "kept")}");
                    }
                    finally { h.Dispose(); }
                }
            }
        });
    }
}
