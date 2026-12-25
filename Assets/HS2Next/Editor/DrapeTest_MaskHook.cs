// DrapeTest, group DI4R (the lead's review item 2): the masks hook (ClothMasks.Reapply) is the one change that reaches every character.
// For characters without a `masks` member it prints, per step (the build, the clothes states, a clothes change), what the game's mask writers wrote and what
// the hook wrote, and a SHA of every mask property on the five mask targets (body, bra, inner top, inner bottom, pantyhose):
//   unit       the masks unit's written tokens of that step (its log line "masks: ..."): float tokens (_alpha_*) and texture tokens (_AlphaMask*)
//   state      CharaStateRealizer.LastMaskWrites (ApplyClothesMasks' property writes of the last state change)
//   hook       ClothMasks' process counters (property writes, texture sets) over the step
//   sha        floats by their bits, textures by name, size, format and (when readable) their raw bytes' hash; never an instance id (the before and after runs are
//              different processes); the counts of properties and textures hashed are the Present
// The counters are read directly, so a rename of ClothMasks or of its counters is a compile error.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class DrapeTest
{
    static readonly string[] MaskFloats = { "_alpha_a", "_alpha_b", "_alpha_c", "_alpha_d" };
    static readonly string[] MaskTextures = { "_AlphaMask", "_AlphaMask2" };
    static readonly Regex FloatToken = new Regex(@"_alpha_[abcd]=", RegexOptions.CultureInvariant);
    static readonly Regex TexToken = new Regex(@"_AlphaMask2?=", RegexOptions.CultureInvariant);

    /// <summary>A SHA over every mask property on the character's mask targets (name, bits / texture identity by content), with the counts hashed.</summary>
    static (string sha, int props, int textures) MaskState(CharaRealization r)
    {
        var sb = new StringBuilder();
        int props = 0, texs = 0;
        var targets = r?.Assembler?.ClothesMaskTargets();
        if (targets == null) return ("none", 0, 0);
        foreach (var (target, mats) in targets)
        {
            sb.Append(target).Append('[').Append(mats.Length).Append("]:");
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (!m) { sb.Append("null;"); continue; }
                sb.Append(m.name).Append('|').Append(m.shader ? m.shader.name : "-").Append('|');
                foreach (var p in MaskFloats)
                {
                    if (!m.HasProperty(p)) continue;
                    sb.Append(p).Append('=').Append(BitConverter.SingleToInt32Bits(m.GetFloat(p)).ToString("x8")).Append(';');
                    props++;
                }
                foreach (var p in MaskTextures)
                {
                    if (!m.HasProperty(p)) continue;
                    sb.Append(p).Append('=').Append(TextureId(m.GetTexture(p))).Append(';');
                    texs++;
                }
            }
        }
        using (var sha = SHA256.Create())
            return (BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).Replace("-", "").Substring(0, 16), props, texs);
    }

    /// <summary>A texture by its content: name, size, format, and the hash of its raw bytes when it is readable.</summary>
    static string TextureId(Texture t)
    {
        if (!t) return "null";
        string s = t.name + " " + t.width + "x" + t.height + " " + t.graphicsFormat;
        if (t is Texture2D t2 && t2.isReadable)
        {
            try
            {
                var raw = t2.GetRawTextureData<byte>();
                ulong h = 1469598103934665603UL;
                for (int i = 0; i < raw.Length; i++) unchecked { h ^= raw[i]; h *= 1099511628211UL; }
                s += " raw " + h.ToString("x16");
            }
            catch (Exception e) { s += " raw ? (" + e.GetType().Name + ")"; }
        }
        else s += " unreadable";
        return s;
    }

    /// <summary>ClothMasks' process counters (property writes, texture sets).</summary>
    static (long writes, long sets) HookCounters() => (ClothMasks.PropertyWrites, ClothMasks.TextureSets);

    sealed class MaskStep
    {
        public CharaRealization R;
        public int LogStart;
        public (long writes, long sets) Hook;
        public List<string> Log;
    }

    static MaskStep MaskBegin(Host h, string k)
    {
        var r = h.Rt.FindChara(k);
        var log = r?.Context?.Edit?.Log;
        return new MaskStep { R = r, Log = log, LogStart = log?.Count ?? 0, Hook = HookCounters() };
    }

    /// <summary>One step's line: the unit's tokens since <paramref name="s"/>, the state's writes, the hook's writes, the SHA with its counts.</summary>
    static (string line, int props, int textures, long hookWrites) MaskEnd(Host h, string k, MaskStep s, string step, bool stateStep)
    {
        var r = h.Rt.FindChara(k);
        var log = r?.Context?.Edit?.Log;
        int from = log != null && ReferenceEquals(log, s.Log) && log.Count >= s.LogStart ? s.LogStart : 0;
        int ft = 0, tt = 0, lines = 0;
        if (log != null)
            for (int i = from; i < log.Count; i++)
            {
                var l = log[i];
                if (l == null || !l.StartsWith("masks:", StringComparison.Ordinal)) continue;
                lines++;
                ft += FloatToken.Matches(l).Count;
                tt += TexToken.Matches(l).Count;
            }
        var hook = HookCounters();
        string hk = $"{hook.writes - s.Hook.writes} writes, {hook.sets - s.Hook.sets} texture sets";
        long hw = hook.writes - s.Hook.writes + hook.sets - s.Hook.sets;
        int state = r?.StateRealizer?.LastMaskWrites ?? -1;
        var (sha, props, texs) = MaskState(r);
        string line = $"{step}: unit {lines} line(s), {ft} float tokens, {tt} texture tokens; state {(stateStep ? state.ToString() : "-")}; hook {hk}; sha {sha} over {props} properties, {texs} textures";
        return (line, props, texs, hw);
    }

    static void Headless_A_MaskHook()
    {
        Group("DI4R", "the masks hook on characters without masks: the game's mask writes, the hook's writes and the mask properties per step", () =>
        {
            var h = NewHost();
            int steps = 0, emptySteps = 0;
            long hookTotal = 0;
            (long writes, long sets) hookBefore = HookCounters();
            try
            {
                void Step(string k, string name, Action act, bool stateStep)
                {
                    var s = MaskBegin(h, k);
                    act();
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var (line, props, texs, hw) = MaskEnd(h, k, s, name, stateStep);
                    Info(line);
                    steps++;
                    if (props == 0 || texs == 0) emptySteps++;
                    hookTotal += hw;
                }
                void States(string k, string who)
                {
                    foreach (var (kind, st, label) in new[] { ("top", 1, "top half"), ("top", 2, "top off"), ("top", 0, "top on"), ("bottom", 2, "bottom off"), ("bottom", 0, "bottom on") })
                    {
                        var states = new Dictionary<string, int> { [kind] = st };
                        Step(k, who + " " + label, () => h.Ok(new { cmd = "chara.clothes", key = k, states }, who + " " + label), true);
                    }
                }

                // a build is read from the character's log's start (the hook's counters from the step's start)
                void Build(string k, string who)
                {
                    var s = new MaskStep { R = h.Rt.FindChara(k), Log = h.Rt.FindChara(k)?.Context?.Edit?.Log, LogStart = 0, Hook = hookBefore };
                    var (line, props, texs, hw) = MaskEnd(h, k, s, who + " build (from the log's start)", false);
                    Info(line);
                    steps++;
                    if (props == 0 || texs == 0) emptySteps++;
                    hookTotal += hw;
                }

                hookBefore = HookCounters();
                string br = BrChan(h);
                h.Frames(3);
                Build(br, "BR-Chan");
                States(br, "BR-Chan");
                var r = h.Rt.FindChara(br);
                string bottomRef = r?.Context?.ClothesEntries?[1]?.Key.ToString();
                Info("BR-Chan's bottom: " + (bottomRef ?? "none"));
                Step(br, "BR-Chan bottom swap", () => SwapBottom(h, br, "MCM_ConstanceFE3H_Outfit#1"), false);
                if (bottomRef != null) Step(br, "BR-Chan bottom back", () => SwapBottom(h, br, bottomRef), false);
                h.Ok(new { cmd = "delete", key = br, undo = false }, "delete BR-Chan");

                hookBefore = HookCounters();
                string he = Hero(h);
                h.Frames(3);
                Build(he, "HERO107");
                States(he, "HERO107");
                h.Ok(new { cmd = "delete", key = he, undo = false }, "delete HERO107");

                var cards = MakerCoreTest.SampleCards(6);
                int ci = 0;
                foreach (var card in cards)
                {
                    hookBefore = HookCounters();
                    var add = h.Rt.Ops.AddCharaFromCard(card);
                    if (add == null || !add.Ok) { Info("card " + ci + ": not added"); ci++; continue; }
                    h.Rt.ApplyNow();
                    string k = add.NewId;
                    h.Frames(3);
                    Build(k, $"card {ci} {System.IO.Path.GetFileName(card)}");
                    Step(k, $"card {ci} top off", () => h.Ok(new { cmd = "chara.clothes", key = k, states = new Dictionary<string, int> { ["top"] = 2 } }, "top off"), true);
                    Step(k, $"card {ci} top on", () => h.Ok(new { cmd = "chara.clothes", key = k, states = new Dictionary<string, int> { ["top"] = 0 } }, "top on"), true);
                    h.Ok(new { cmd = "delete", key = k, undo = false }, "delete");
                    ci++;
                }
            }
            finally { h.Dispose(); }
            Check($"every step was measured with mask properties and textures present (present: {steps} steps, {emptySteps} without properties or textures); the hook wrote nothing on characters without masks",
                  steps > 0 && emptySteps == 0 && hookTotal == 0, $"hook writes {hookTotal}; {emptySteps} of {steps} steps without properties or textures");
        });
    }

    static void SwapBottom(Host h, string k, string item)
    {
        var op = new StudioOps(h.Rt).ChangeItem(new[] { k }, "appearance.coord.clothes.bottom.item", item);
        if (op == null || !op.Ok) Check("the bottom " + item + " dressed", false, op?.Code + " " + op?.Message);
    }
}
