// TearLookTest, R's part of the light path for shot holes (11; R2's design note, approved
// by the lead 20:44): a shot's holes reach the block by R2's ClothHolesCommand (the record "chara.cloth.looks"); the cloth part follows them by the character's look
// alone (ClothLook.FollowHoles), and the masks follow a narrowly made row at its reveal, which waits by the shot rule (ClothMasks). Both variants.
//   QLP1 (headless) a holes-only change follows the look narrowly: the touched row's holes, texture and count, no other row's mark, no stream; a renderer's
//        first hole makes its row there; the reveal waits by the shot rule (none on the hit's frame); a character without a look syncs; a user's own edit
//        (a tool's hole, a slider) while a shot's reveal is held back reveals at once; recorded edits keep the shot holes through undo and redo (R2's (b))
//   QLP2 (graphics) three shot holes on a character without a look (the light path, the reveal held back): the revealed masks equal, byte
//        for byte, those of the same holes made by the tool (the blocking path)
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
    /// <summary>One shot's holes by the light path (R2's ClothHolesCommand, NotRecorded, as ClothShotHoles commits a frame's hits), applied; the command's result.</summary>
    static CommandResult ShotHoles(Host h, string k, params (ClothGarmentKey key, Vector3 rest, float r, long seed)[] holes)
    {
        var l = holes.Select(x => (x.key, ClothSmallHole.Of(x.rest.x, x.rest.y, x.rest.z, x.r, x.seed, ClothSmallHole.FromShot))).ToList();
        var res = h.Session.Commands.Execute(new ClothHolesCommand(k, l), ExecuteOptions.NotRecorded);
        h.Rt.ApplyNow();
        return res;
    }

    /// <summary>The shot holes of a garment's entry, by seed, in words (QLP1's comparisons).</summary>
    static string ShotSig(Host h, string k, ClothGarmentKey key) =>
        string.Join(",", (BlockOf(h, k).FindLook(key)?.Holes ?? new List<ClothSmallHole>()).Where(x => x.From == ClothSmallHole.FromShot).Select(x => x.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    static void LookH_M3_LightPath()
    {
        Group("QLP1", "the light path for shot holes, R's part (headless): a holes-only change follows the look narrowly (ClothLook.FollowHoles, not the character's Sync): the touched row's holes, texture and count, no other row's mark written, no stream derived; a renderer's first hole makes its row there; the reveal waits by the shot rule (none on the hit's frame); a character without a look syncs; recorded edits keep the shot holes through undo and redo (R2's invariant (b))", () =>
        {
            if (!MarkDeclared) { Warn("QLP1: the garment shaders do not declare _HS2_TEAR in this tree (G's set absent): not checked"); return; }
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    var inst = Inst(h, br, key);
                    var bottom = Worn(h, br, "clothes:bottom", BottomRenderer)?.Key;
                    if (!Check($"QLP1{vt}: the top as cloth and her bottom worn (setup)", inst != null && bottom != null, "none")) continue;
                    var sp = inst.SourcePositions;
                    // (1) a character without a look: its first shot hole syncs the character (the light path needs a look); the row is made, its reveal waits
                    long f0 = ClothLook.HoleFollows, lc0 = ClothMasks.LookCoverages;
                    var r1 = ShotHoles(h, br, (key, (Vector3)sp[sp.Length / 3], 0.05f, 101));
                    var look = h.Part.LookNow(br);
                    var top = look?.RowOf(key);
                    long lc1 = ClothMasks.LookCoverages;
                    bool pending1 = look?.RevealPending ?? false;
                    Check($"QLP1{vt}: a first shot hole on a character without a look: the command applied, the character synced (narrow follows {ClothLook.HoleFollows - f0}), the row made with the mark (present: {top?.Mark ?? "no row"}); no reveal on the hit's frame (the clause ran {lc1 - lc0} times, a reveal held back {pending1})",
                          r1.Ok && ClothLook.HoleFollows == f0 && top != null && top.Mark == ClothLook.MarkOn && top.Holes.Count == 1 && lc1 == lc0 && pending1, r1.Code + " " + r1.Message);
                    if (top == null) continue;
                    h.Until(() => !(h.Part.LookNow(br)?.RevealPending ?? false), 5);
                    h.Frames(2);
                    long lc2 = ClothMasks.LookCoverages;
                    Check($"QLP1{vt}: its reveal came by the shot rule (present: the clause ran {lc2 - lc1} times after the wait)", lc2 > lc1, $"clause {lc2 - lc1}");
                    // (2) a renderer's first hole on a character with a look: the row made narrowly (her bottom, not cloth: a look copy)
                    var bsp = SmrOf(h, br, bottom.Value)?.sharedMesh?.vertices;
                    long f1 = ClothLook.HoleFollows, fb1 = ClothLook.HoleFollowFallbacks, cm1 = ClothLook.CopiesMade, lc3 = ClothMasks.LookCoverages;
                    int topDer = top.Derivations;
                    var r2 = ShotHoles(h, br, (bottom.Value, bsp != null && bsp.Length > 0 ? bsp[bsp.Length / 2] : Vector3.zero, 0.05f, 201));
                    look = h.Part.LookNow(br);
                    var bot = look?.RowOf(bottom.Value);
                    Check($"QLP1{vt}: her bottom's first shot hole made its row narrowly (narrow follows {ClothLook.HoleFollows - f1}, to the Sync {ClothLook.HoleFollowFallbacks - fb1}): a look copy {(bot?.LookCopy != null)}, channel 6 at reach {F(bot?.Reach ?? -1f, 3)}, mark {bot?.Mark ?? "no row"}; the top not derived again ({top.Derivations - topDer}); no reveal on the hit's frame ({ClothMasks.LookCoverages - lc3})",
                          r2.Ok && ClothLook.HoleFollows == f1 + 1 && ClothLook.HoleFollowFallbacks == fb1 && bot != null && bot.LookCopy != null && ClothLook.CopiesMade == cm1 + 1 && bot.Reach > 0f && bot.Mark == ClothLook.MarkOn &&
                          top.Derivations == topDer && ClothMasks.LookCoverages == lc3, r2.Code + " " + r2.Message);
                    if (bot == null) continue;
                    h.Until(() => !(h.Part.LookNow(br)?.RevealPending ?? false), 5);
                    h.Frames(2);
                    // (3) a later shot hole on the top: only the top's holes, texture, count and mark; no other row's mark, no stream, no copy
                    long f2 = ClothLook.HoleFollows, fb2 = ClothLook.HoleFollowFallbacks, mw2 = ClothLook.MarkWrites, sw2 = ClothLook.StreamWrites, cm2 = ClothLook.CopiesMade, lc4 = ClothMasks.LookCoverages;
                    int botDer = bot.Derivations, topMarked = top.MarkedMaterials;
                    var at3 = (Vector3)sp[2 * sp.Length / 3];
                    var r3 = ShotHoles(h, br, (key, at3, 0.04f, 102));
                    look = h.Part.LookNow(br);
                    top = look.RowOf(key);
                    var held = BlockOf(h, br).FindLook(key)?.Holes;
                    var mat = SmrOf(h, br, key).sharedMaterials.FirstOrDefault(m => { var kw = ClothLook.KeywordOf(m); return kw.isValid && m.IsKeywordEnabled(kw); });
                    var tex = mat ? mat.GetTexture(ClothLook.PropertyPrefix + "HoleTex") as Texture2D : null;
                    float[] px = tex ? tex.GetPixelData<float>(0).ToArray() : null;
                    var u = top.Values.Uniforms(top.Holes.Count);
                    bool texOk = px != null && px.Length >= 8 && px[4] == at3.x && px[5] == at3.y && px[6] == at3.z && px[7] == 0.04f;
                    bool uniOk = mat && mat.GetVector(ClothLook.PropertyPrefix + "Misc") == new Vector4(u[8], u[9], u[10], u[11]) && mat.GetVector(ClothLook.PropertyPrefix + "Fray") == new Vector4(u[0], u[1], u[2], u[3]);
                    Check($"QLP1{vt}: a later shot hole on the top followed narrowly (narrow follows {ClothLook.HoleFollows - f2}, to the Sync {ClothLook.HoleFollowFallbacks - fb2}): the row's holes {top.Holes.Count} = the block's {held?.Count}, the hole texture's second texel = the hole {texOk}, the uniforms with the count {uniOk}; mark writes {ClothLook.MarkWrites - mw2} = the top's marked materials {topMarked} (none on her bottom: its derivations {bot.Derivations - botDer}), streams {ClothLook.StreamWrites - sw2}, copies {ClothLook.CopiesMade - cm2}; no reveal on the hit's frame ({ClothMasks.LookCoverages - lc4})",
                          r3.Ok && ClothLook.HoleFollows == f2 + 1 && ClothLook.HoleFollowFallbacks == fb2 && top.Holes.Count == 2 && held?.Count == 2 && texOk && uniOk && ClothLook.MarkWrites - mw2 == topMarked && topMarked > 0 &&
                          bot.Derivations == botDer && ClothLook.StreamWrites == sw2 && ClothLook.CopiesMade == cm2 && ClothMasks.LookCoverages == lc4, r3.Code + " " + r3.Message);
                    h.Until(() => !(h.Part.LookNow(br)?.RevealPending ?? false), 5);
                    h.Frames(2);
                    // (5) the lead's 21:3x caution: a user's own edit while a shot's reveal is held back reveals at once (the held-back state never swallows it)
                    var user = ExecuteOptions.From(CommandSource.User);
                    var r5 = ShotHoles(h, br, (key, (Vector3)sp[sp.Length / 5], 0.04f, 103));
                    bool held5 = h.Part.LookNow(br)?.RevealPending ?? false;
                    long lc5 = ClothMasks.LookCoverages;
                    var xw = Here(h, br, key);
                    var tool = h.Ops.UndressHoles(br, key.Part, key.Renderer, new[] { new UndressHoleAdd { At = xw[xw.Length / 7], Radius = 0.04f } }, null, false, user);
                    h.Rt.ApplyNow();
                    bool after5 = h.Part.LookNow(br)?.RevealPending ?? true;
                    long lc5a = ClothMasks.LookCoverages;
                    var r6 = ShotHoles(h, br, (key, (Vector3)sp[sp.Length / 6], 0.04f, 104));
                    bool held6 = h.Part.LookNow(br)?.RevealPending ?? false;
                    long lc6 = ClothMasks.LookCoverages;
                    var drag = h.Ops.UndressLook(br, key.Part, key.Renderer, Newtonsoft.Json.Linq.JObject.FromObject(new { frayWidth = 0.12f }), null, user);
                    h.Rt.ApplyNow();
                    bool after6 = h.Part.LookNow(br)?.RevealPending ?? true;
                    long lc6a = ClothMasks.LookCoverages;
                    Check($"QLP1{vt}: a user's own edit while a shot's reveal is held back reveals at once (the lead's 21:3x caution): a tool's small hole (held back before {held5}, after {after5}; the clause ran {lc5a - lc5} times in its apply), a «Fray width» drag to 12 mm (held back before {held6}, after {after6}; the clause ran {lc6a - lc6} times)",
                          r5.Ok && held5 && tool.Ok && !after5 && lc5a > lc5 && r6.Ok && held6 && drag.Ok && !after6 && lc6a > lc6, $"shot {r5.Code}, tool {tool.Code} {tool.Message}, shot {r6.Code}, drag {drag.Code} {drag.Message}");
                    h.Frames(2);
                    // (4) R2's invariant (b): recorded edits keep the shot holes; undo and redo of each bring its own before / after back with them
                    string shots = ShotSig(h, br, key);
                    var steps = new List<string>();
                    bool keep = true;
                    void Keep(string what) { string s = ShotSig(h, br, key); bool ok = s == shots; keep &= ok; steps.Add($"{what}: {(ok ? "kept" : "LOST (" + s + ")")}"); }
                    var lk = h.Ops.UndressLook(br, key.Part, key.Renderer, Newtonsoft.Json.Linq.JObject.FromObject(new { frayWidth = 0.06f }), null, ExecuteOptions.From(CommandSource.User));
                    h.Rt.ApplyNow();
                    Keep("«Tear look» (a value, one entry)");
                    string qe = RunErr(h, h.Ops.UndressQuickTear(br, key.Part, key.Renderer, 7, false, ExecuteOptions.From(CommandSource.User)), "«Quick tear»");
                    Keep("«Quick tear»");
                    var u1 = h.Session.Commands.Undo(); h.Rt.ApplyNow(); h.Frames(2); Keep("undo «Quick tear»");
                    var u2 = h.Session.Commands.Undo(); h.Rt.ApplyNow(); h.Frames(2); Keep("undo «Tear look»");
                    var d1 = h.Session.Commands.Redo(); h.Rt.ApplyNow(); h.Frames(2); Keep("redo «Tear look»");
                    var d2 = h.Session.Commands.Redo(); h.Rt.ApplyNow(); h.Frames(2); Keep("redo «Quick tear»");
                    Check($"QLP1{vt}: R2's invariant (b): the shot holes [{shots}] are kept by a recorded value edit and a «Quick tear», and by the undo and redo of each ({string.Join("; ", steps)})",
                          lk.Ok && qe == null && u1.Ok && u2.Ok && d1.Ok && d2.Ok && shots.Length > 0 && keep, $"look {lk.Code}, quick tear {qe}, undo {u1.Code}/{u2.Code}, redo {d1.Code}/{d2.Code}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    /// <summary>The coverage textures a masks object holds now (upper, lower, bra), each by a hash of its bytes and its length; <paramref name="bytes"/> their total.</summary>
    static string MaskBytes(ClothMasks m, out int bytes)
    {
        bytes = 0;
        if (m == null) return "no masks object";
        var sb = new System.Text.StringBuilder();
        foreach (var n in new[] { ClothMaskSet.UpperName, ClothMaskSet.LowerName, ClothMaskSet.BraName })
        {
            var t = m.TextureOf(n);
            if (!t) { sb.Append(n).Append(":-;"); continue; }
            var raw = t.GetRawTextureData<byte>().ToArray();
            bytes += raw.Length;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                sb.Append(n).Append(':').Append(BitConverter.ToString(sha.ComputeHash(raw), 0, 8).Replace("-", "")).Append('/').Append(raw.Length).Append(';');
        }
        return sb.ToString();
    }

    static void LookR_A2_LightPath()
    {
        Group("QLP2", "the light path for shot holes, the reveal (graphics): three shot holes on a character without a look (the follow narrow, the reveal held back by the shot rule) reveal masks equal byte for byte to those of the same holes made by the tool (the reveal at once)", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!pl.Ok) { Check("QLP2: the production URP asset and a graphics device", false, SystemInfo.graphicsDeviceType.ToString()); return; }
                if (!MarkDeclared) { Check("QLP2: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    string a = null, b = null, why = null;
                    int bytesA = 0, bytesB = 0;
                    for (int pass = 0; pass < 2 && why == null; pass++)
                    {
                        // the lead's 22:3x ruling (a fixture change after the 22:30 result: BR-Chan's own outfit has no game mask, so neither path made a texture): the
                        // masked outfit (7.2's coverage fixture) with its top as cloth, where the game masks exist
                        var (h, br, keys) = WalkScene(panel, true, KindsFrom(4), MaskedTop);
                        var key = keys != null && keys.Count > 0 ? keys[0] : default;
                        try
                        {
                            var inst = keys == null ? null : Inst(h, br, key);
                            if (inst == null) { why = "the masked top as cloth: none"; break; }
                            var sp = inst.SourcePositions;
                            var holes = new[] { ((Vector3)sp[sp.Length / 4], 0.05f, 301L), ((Vector3)sp[sp.Length / 2], 0.05f, 302L), ((Vector3)sp[3 * sp.Length / 4], 0.05f, 303L) };
                            if (pass == 0)
                            {
                                foreach (var (p, r, s) in holes) { var res = ShotHoles(h, br, (key, p, r, s)); if (!res.Ok) why = "a shot's holes: " + res.Code + " " + res.Message; h.Frames(1); }
                                h.Until(() => !(h.Part.LookNow(br)?.RevealPending ?? false) && !(h.Part.CharaState(br)?.CoverageDirty ?? false), 10);
                                h.Frames(2);
                                a = MaskBytes(h.Part.CharaState(br)?.Masks, out bytesA);
                            }
                            else
                            {
                                Edit(h, br, bl =>
                                {
                                    var e = ClothLooks.Ensure(bl, key, out string w);
                                    if (e == null) return w ?? "no entry";
                                    foreach (var (p, r, s) in holes) ClothLooks.AddHole(e, ClothSmallHole.Of(p.x, p.y, p.z, r, s, ClothSmallHole.FromTool), out _);
                                    return null;
                                });
                                h.Frames(3);
                                b = MaskBytes(h.Part.CharaState(br)?.Masks, out bytesB);
                            }
                        }
                        finally { h.Dispose(); }
                    }
                    Info($"QLP2{vt}: the light path's masks [{a}]; the tool's [{b}]");
                    Check($"QLP2{vt}: three shot holes by the light path (the follow narrow, the reveal held back by the shot rule) reveal masks equal byte for byte to those of the same holes made by the tool (the reveal at once) (present: {bytesA} / {bytesB} bytes)",
                          why == null && a != null && a == b && bytesA > 0 && bytesB > 0, why ?? $"light path [{a}], tool [{b}]");
                }
            }
        });
    }
}
