// UiPanelsTest.play group U74 (Phase 7.4 package U, 19.7): the hair physics UI in the app with the UI in Editor play mode (same harness and
// Ctx as UiPanelsTest), driven like a user (clicks and drags through the UI panel's pointer events, as ui.input sends them) and judged by element states, the cloth
// blocks, the chain instances, bone positions and the history. Every check starts from a new scene with BR-Chan (the SFW female target of Tools/targets.json) added
// by the UI's operation with the app's defaults (her animation as loaded, the clock running), and the part is switched on through the State tab's «Hair physics»
// section (the product's way). The one-second rule: the visible change within about 1 s of real time at the default strength.
//   U74-1 (IQ1)  the section: closed it reads nothing, open it lists the character's parts with chains (BR-Chan: 5); «New physics» on the back hair: the status line
//                and the instance within 1 s, one entry «Hair physics»; twins in dance_00 from the same frame (a second BR-Chan left on the game's chains): before
//                the switch their back hair tips agree, within 1 s after it they differ by more than 0.01 (and 3 x the agreement)
//   U74-2 (IQ2)  the panel's «Compare with the game's swing» on: the part's game chains run within 1 s, «Showing the game's swing», no entry; off: back
//   U74-3 (IQ3)  «Stiffness» dragged to 4 (one entry «Hair physics»): with twins in dance_00 the stiff one's tip swings less than its twin's within 1 s (the front hair, in its
//                chain root's parent frame: the lead's rulings of 13:0x, 15:4x and 16:0x)
//   U74-4 (IQ4)  the Scene panel's «Wind» on (one entry «Wind», 3 m/s): a back hair tip tilts >= 10 degrees within 1 s; off: back under 5 degrees
//   U74-5 (IQ5)  «Paint stiffness», one stroke over the back hair in the view: painted particles > 0, one entry «Paint hair stiffness», the overlay's colours
//                change within 1 s
//   U74-6 (IQ6)  «Game» on the part: its game chains run again within 1 s, the instance goes, one entry «Hair physics»
//   U74-7 (IQ7)  an accessory with one strand under new physics: the panel says «No neighbouring strands were found…»
//   U74-8 (IQ8)  every key of the #U74 block has en, ja and zh-Hans cells
//   U74-9 (IQ9)  the steps above (switch, a value, a stroke, the wind) each undone through edit.undo and redone, then saved and loaded through the File actions
//   U74-10 (spec 13, IG5's UI side) the Drape panel and the «Cloth» section: BR-Chan's top made cloth by the panel's «Make cloth» shows «These pieces stop
//                swinging while this garment is cloth: o_top_h2main_2_b_a» exactly (the top's hidden half left out, printed); before it no garment row has the line,
//                and the bottom made cloth shows none
//   U74-11 (T's rehearsal, 11-18: the save toast over the panel's first slider ate the first press) a press on «Stiffness» where a fresh toast covers it moves the
//                slider (one entry «Hair physics»); control: a toast that picks as before (pickingMode Position, a press dismisses it) eats the same press
// Images of the character stay on the screen and are never read or written; judged by numbers only.
// Run alone: & Tools\unity_batch.ps1 -Method UiPanelsTest.Run -NoQuit -MethodArgs @('-only','U74')
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using HS2Next.App;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI;
using HS2Next.UI.Bridge;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using HS2Next.UI.Widgets;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiPanelsTest
{
    [UnityEditor.InitializeOnLoadMethod]
    static void RegisterU74Group()
    {
        if (!Groups.Any(g => g.id == "U74")) Groups.Add(("U74", U74Group));
    }

    const string U74Back = "hair:back";
    /// <summary>U74-3's part (the lead's rulings of 2026-11-18 15:4x and 16:0x, K17/K18): BR-Chan's front hair, the part whose 1 s spread at «Stiffness» 4
    /// is under shape 1's by 72-75 % at each of five dance_00 offsets in the deterministic probe; the back hair rests on the back and its contacts
    /// drive the tip (-2 % at one offset), so it missed the 20 %-at-every-offset rule.</summary>
    const string U74Stiff = "hair:front";
    /// <summary>The one-second rule's bar (s of real time) and how long a wait goes on before it is read as a miss.</summary>
    const double U74Second = 1.0, U74Cap = 3.0;

    static IEnumerator U74Group(Ctx c)
    {
        var parts = new (string id, Func<Ctx, IEnumerator> run)[]
        {
            ("U74-1", U74Section), ("U74-2", U74Compare), ("U74-3", U74Stiffness), ("U74-4", U74Wind), ("U74-5", U74Paint), ("U74-6", U74Game),
            ("U74-7", U74Accessory), ("U74-8", U74Strings), ("U74-9", U74SaveUndo), ("U74-10", U74DrapeShared), ("U74-11", U74ToastPass),
        };
        foreach (var (id, run) in parts)
        {
            c.Group = id;
            var e = run(c);
            while (true)
            {
                bool more;
                try { more = e.MoveNext(); }
                catch (Exception ex) { c.Check(false, "threw " + ex); break; }
                if (!more) break;
                yield return e.Current;
            }
            if (c.Ui.Tools.Running) c.Ui.Tools.End(c.Ui.Tools.Current);
            while (c.Ui.Dialogs.IsModalOpen) c.Ui.Dialogs.CloseCurrent();
        }
        c.Group = "U74";
        yield return NewScene(c);
    }

    // ---------------------------------------------------------------- the fixture

    /// <summary>A new scene with <paramref name="count"/> BR-Chans added by the UI's operation with the app's defaults, built, the first selected.</summary>
    static IEnumerator U74Fresh(Ctx c, int count, List<string> ids)
    {
        ids.Clear();
        yield return NewScene(c);
        var ui = c.Ui;
        for (int i = 0; i < count; i++)
        {
            var add = ui.ShowResult(ui.Ops.AddChara(c.FemaleCard, null, null, -1, new CardAddOptions { UseCardState = ui.Options.Bool(OptionDefs.AddUseCardState) }, UiContext.User()));
            if (add == null || !add.Ok || add.NewIds.Count == 0) { c.Check(false, "the UI's add of BR-Chan: " + add?.Message); yield break; }
            ids.Add(add.NewIds[0]);
        }
        var ok = new bool[1];
        yield return WaitFor(() => ids.All(id => c.App.Runtime.FindChara(id)?.State == RealizationState.Built), 240, ok);
        if (!ok[0]) { c.Check(false, "built: " + string.Join(", ", ids.Select(id => id + " " + c.App.Runtime.FindChara(id)?.State))); ids.Clear(); yield break; }
        ui.Ops.Select(new[] { ids[0] });
        yield return PlayModeHarness.WaitFrames(5);
    }

    /// <summary>The State tab of the selected character with the section «Hair physics» open (clicked open through the panel when <paramref name="click"/>).</summary>
    static IEnumerator U74OpenSection(Ctx c, ChainsSection[] got, bool click = false)
    {
        got[0] = null;
        c.Ui.Shell.FocusPanel("inspector");
        yield return PlayModeHarness.WaitFrames(3);
        var root = c.Ui.Shell.PanelRoot("inspector");
        var insp = root as InspectorPanel ?? root?.Q<InspectorPanel>();
        insp?.Chara?.ShowTab("state");
        yield return PlayModeHarness.WaitFrames(4);
        var s = insp?.Q<ChainsSection>();
        if (s != null && !s.Fold.value)
        {
            if (click)
            {
                // the fold's own toggle: a click at its centre (U74Click would open the fold first)
                var t = s.Fold.Q<Toggle>();
                if (t != null)
                {
                    for (var x = t.hierarchy.parent; x != null; x = x.hierarchy.parent)
                        if (x is ScrollView sv) sv.ScrollTo(t);
                    yield return PlayModeHarness.WaitFrames(3);
                    U74Pointer(c, "click", t.worldBound.center);
                }
            }
            else s.Fold.value = true;
            yield return PlayModeHarness.WaitFrames(3);
        }
        got[0] = s;
    }

    /// <summary>A click at the centre of <paramref name="e"/> through the UI panel's pointer events (as ui.input sends them), after opening its folds and
    /// scrolling it into view and waiting for anything over it (a toast) to go.</summary>
    static IEnumerator U74Click(Ctx c, VisualElement e, bool[] ok)
    {
        ok[0] = false;
        if (e == null || e.panel == null) yield break;
        for (var x = e.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is Foldout f && !f.value) f.value = true;
        yield return PlayModeHarness.WaitFrames(2);
        for (var x = e.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is ScrollView sv) sv.ScrollTo(e);
        yield return PlayModeHarness.WaitFrames(3);
        // a panel may rebuild its rows meanwhile: a detached element is found again by its name under the UI root (a row's elements keep their names)
        string nm = e.name;
        var root = c.Host.Root;
        bool standing = false;
        for (int i = 0; i < 300; i++)
        {
            if (e.panel == null && !string.IsNullOrEmpty(nm) && root != null) e = root.Q(nm) ?? e;
            if (e.panel != null)
            {
                var at = e.worldBound.center;
                var picked = e.panel.Pick(at);
                if (picked == e || (picked != null && picked.FindCommonAncestor(e) == e)) { standing = true; break; }
            }
            yield return null;
        }
        if (e.panel == null) { c.Info("U74Click: " + nm + " is not on the panel any more: no click"); yield break; }
        if (!standing) c.Info("U74Click: " + nm + " is covered at its centre: clicked anyway");
        var p = e.worldBound.center;
        ok[0] = UiCommands.Send(c.Host, new JObject { ["type"] = "pointer", ["phase"] = "click", ["x"] = p.x, ["y"] = p.y, ["button"] = 0, ["clicks"] = 1 }, out _);
        yield return PlayModeHarness.WaitFrames(2);
    }

    static bool U74Pointer(Ctx c, string phase, Vector2 p, int button = 0) =>
        UiCommands.Send(c.Host, new JObject { ["type"] = "pointer", ["phase"] = phase, ["x"] = p.x, ["y"] = p.y, ["button"] = button, ["clicks"] = 1 }, out _);

    /// <summary>A drag of a number row's slider through the panel's pointer events from its value to <paramref name="to"/> (past the end for the end).</summary>
    static IEnumerator U74Drag(Ctx c, NumberSlider s, double to)
    {
        for (var x = s.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is Foldout f && !f.value) f.value = true;
        yield return PlayModeHarness.WaitFrames(2);
        for (var x = s.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is ScrollView sv) sv.ScrollTo(s);
        yield return PlayModeHarness.WaitFrames(3);
        var track = (VisualElement)s.Slider?.Q("unity-drag-container") ?? s.Slider;
        if (track == null) yield break;
        var r = track.worldBound;
        double min = s.Min ?? 0, max = s.Max ?? 1;
        float At(double v) => r.xMin + r.width * (float)Math.Max(0, Math.Min(1, (v - min) / (max - min)));
        float y = r.center.y, x0 = At(s.Value), x1 = to >= max ? r.xMax + 30f : to <= min ? r.xMin - 30f : At(to);
        U74Pointer(c, "down", new Vector2(x0, y));
        yield return PlayModeHarness.WaitFrames(2);
        U74Pointer(c, "move", new Vector2((x0 + x1) / 2f, y));
        yield return PlayModeHarness.WaitFrames(2);
        U74Pointer(c, "move", new Vector2(x1, y));
        yield return PlayModeHarness.WaitFrames(2);
        U74Pointer(c, "up", new Vector2(x1, y));
        yield return PlayModeHarness.WaitFrames(3);
    }

    /// <summary>Waits until <paramref name="done"/> holds, at most <see cref="U74Cap"/> s; the real time it took (or -1).</summary>
    static IEnumerator U74Within(Func<bool> done, double[] seconds)
    {
        var sw = Stopwatch.StartNew();
        seconds[0] = -1;
        while (sw.Elapsed.TotalSeconds < U74Cap)
        {
            if (done()) { seconds[0] = sw.Elapsed.TotalSeconds; yield break; }
            yield return null;
        }
    }

    /// <summary>A check that also answers whether it passed (a group stops on a missing fixture).</summary>
    static bool U74Ok(Ctx c, bool ok, string what)
    {
        c.Check(ok, what);
        return ok;
    }

    static ClothPart U74Part(Ctx c) => c.App.Runtime.GetPart<ClothPart>();
    static ChainInstance U74Inst(Ctx c, string id, string part = U74Back) => U74Part(c)?.ChainInstanceOf(id, part);
    static int U74Undos(Ctx c) => c.App.Session.Commands.UndoList.Count;
    static string U74G(double v) => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The section's switch of a part to «New physics» by a click; the time until its status line and the instance stand.</summary>
    static IEnumerator U74SwitchOn(Ctx c, ChainsSection s, string id, string part, double[] took)
    {
        took[0] = -1;
        string tag = ChainsCalls.Tag(part);
        var b = s?.Q<Button>("chains-section-" + tag + "-new");
        if (!U74Ok(c, b != null, "Present: the section's «New physics» of " + part)) yield break;
        var ok = new bool[1];
        var sw = Stopwatch.StartNew();
        yield return U74Click(c, b, ok);
        var status = s.Q<Label>("chains-section-" + tag + "-status");
        while (sw.Elapsed.TotalSeconds < U74Cap)
        {
            var ch = U74Inst(c, id, part);
            if (ch != null && ch.Particles > 0 && status != null && status.resolvedStyle.display == DisplayStyle.Flex && status.text == ChainsCalls.StatusText(c.Ui, new ChainsPartRow { Part = part, On = true }, ch))
            {
                took[0] = sw.Elapsed.TotalSeconds;
                break;
            }
            yield return null;
        }
    }

    /// <summary>The panel shown (by its action when it is not), at its character's part.</summary>
    static IEnumerator U74ShowPanel(Ctx c, string id, string part, ChainsPanel[] got)
    {
        got[0] = null;
        if (!ChainsUiModule.PanelShown(c.Ui)) c.Ui.Registry.Run(ActionIds.ChainsPanel, "test");
        yield return PlayModeHarness.WaitFrames(4);
        var p = ChainsPanel.Current;
        if (p != null && part != null)
        {
            string name = "chains-part-" + ChainsCalls.Tag(part) + "-name";
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < U74Second && !(p.Q<Button>(name)?.panel != null && p.Parts.Any(x => x.Part == part && x.On))) yield return null;   // the panel has read the part
            var ok = new bool[1];
            yield return U74Click(c, p.Q<Button>(name), ok);
            yield return PlayModeHarness.WaitFrames(3);
        }
        got[0] = p;
    }

    /// <summary>The deepest bone of the part's longest chain (a bone with a transform), or null.</summary>
    static Transform U74TipBone(ChainInstance ch)
    {
        if (ch == null) return null;
        int best = -1, bestLen = -1, bestLocal = -1;
        for (int k = 0; k < ch.BoneCount; k++)
        {
            if (!ch.Bone(k)) continue;
            int ci = ch.ChainOf(k);
            int len = ci >= 0 && ci < ch.Chains.Count ? ch.Chains[ci].ParticleCount : 0;
            int loc = ch.LocalIndex(k);
            if (len > bestLen || (len == bestLen && ch.ChainOf(best) == ci && loc > bestLocal)) { best = k; bestLen = len; bestLocal = loc; }
        }
        return best >= 0 ? ch.Bone(best) : null;
    }

    static Transform U74Find(Transform root, string name)
    {
        if (!root) return null;
        if (root.name == name) return root;
        foreach (Transform t in root)
        {
            var f = U74Find(t, name);
            if (f) return f;
        }
        return null;
    }

    /// <summary>A bone's position in its character's root frame.</summary>
    static Vector3 U74Local(Ctx c, string id, Transform t)
    {
        var root = c.App.Runtime.FindChara(id)?.Root;
        return root && t ? root.transform.InverseTransformPoint(t.position) : Vector3.zero;
    }

    /// <summary>The twins' animation: dance_00 (11/5/0) from time 0 at speed 1 on both in one operation (the same frame).</summary>
    static bool U74Dance(Ctx c, List<string> ids)
    {
        var row = c.App.Db?.FindAnime(11, 5, 0);
        if (row == null) return false;
        return c.Ui.Ops.SetAnimation(ids, row, 0f, 1f, null, null, UiContext.User()).Ok;
    }

    // ---------------------------------------------------------------- U74-1 (IQ1)

    static IEnumerator U74Section(Ctx c)
    {
        var ids = new List<string>();
        yield return U74Fresh(c, 2, ids);
        if (ids.Count < 2) yield break;
        string a = ids[0], b = ids[1];
        c.Check(ActionManifest.Contains(ActionIds.ChainsPanel) && c.Ui.Registry.Actions.TryGet(ActionIds.ChainsPanel, out _), "the action chains.panel stands in the manifest and the registry");
        c.Ui.Shell.FocusPanel("inspector");
        yield return PlayModeHarness.WaitFrames(3);
        var root = c.Ui.Shell.PanelRoot("inspector");
        var insp = root as InspectorPanel ?? root?.Q<InspectorPanel>();
        insp?.Chara?.ShowTab("state");
        yield return PlayModeHarness.WaitFrames(4);
        var s = insp?.Q<ChainsSection>();
        if (!U74Ok(c, s != null && !s.Fold.value, "the section «Hair physics» stands in the State tab, closed")) yield break;
        var drape = insp.Q<DrapeSection>();
        c.Check(drape != null && s.parent == drape.parent && s.parent.IndexOf(s) == s.parent.IndexOf(drape) + 1, "it stands right after «Cloth»");
        int r0 = s.Reads;
        yield return PlayModeHarness.WaitFrames(30);
        c.Check(s.Reads == r0, "a closed section reads nothing (" + (s.Reads - r0) + " reads)");
        var sec = new ChainsSection[1];
        yield return U74OpenSection(c, sec, click: true);
        s = sec[0];
        c.Check(s != null && s.Fold.value && s.Reads > r0, "Present: clicked open, it reads (" + (s != null ? s.Reads - r0 : -1) + ")");
        if (s == null) yield break;
        var worn = U74Part(c).Worn(a)?.Where(p => p.Chains > 0).Select(p => p.Part).Distinct().ToList() ?? new List<string>();
        var rows = s.Q("chains-section-list")?.Children().ToList() ?? new List<VisualElement>();
        c.Check(rows.Count == worn.Count && worn.Count == 5, $"the section lists BR-Chan's {worn.Count} parts with chains ({rows.Count} rows: {string.Join(", ", rows.Select(x => x.name))})");
        c.Check(worn.All(p => s.Q<SegmentedButtons>("chains-section-" + ChainsCalls.Tag(p) + "-switch")?.Index == 0), "every part shows «Game»");
        c.Check(s.Q("chains-section-none")?.resolvedStyle.display == DisplayStyle.None, "the empty note is hidden");

        // the twins in dance_00 from the same frame: their back hair tips agree while both run the game's chains
        c.Check(U74Dance(c, ids), "Present: dance_00 on both from the same frame");
        yield return PlayModeHarness.WaitRealtime(1.0);
        var dbA = c.App.Runtime.FindChara(a)?.Motion?.Get<HS2Next.Motion.DynamicBones.DynamicBoneStage>();
        // the back hair's longest chain (hair part 0, back), its deepest bone
        var hairChain = dbA?.Chains.Where(x => x.Category == HS2Next.Motion.DynamicBones.DynamicBoneCategory.Hair && x.Kind == 0 && x.ParticleCount > 1)
            .OrderByDescending(x => x.ParticleCount).FirstOrDefault();
        string tipName = null;
        if (hairChain != null)
        {
            Transform deepest = null;
            for (int i = hairChain.ParticleCount - 1; i >= 0 && !deepest; i--) deepest = hairChain.ParticleTransform(i);
            tipName = deepest ? deepest.name : null;
        }
        var rootA = c.App.Runtime.FindChara(a)?.Root;
        var rootB = c.App.Runtime.FindChara(b)?.Root;
        var tipA = tipName != null && rootA ? U74Find(rootA.transform, tipName) : null;
        var tipB = tipName != null && rootB ? U74Find(rootB.transform, tipName) : null;
        if (!U74Ok(c, tipA && tipB, "Present: a back hair bone on both twins (" + tipName + ")")) yield break;
        double control = 0;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 1.0)
        {
            control = Math.Max(control, (U74Local(c, a, tipA) - U74Local(c, b, tipB)).magnitude);
            yield return null;
        }
        c.Info("U74-1 the twins' back hair tips on the game's chains differ by at most " + U74G(control) + " over 1 s");
        int undos = U74Undos(c);
        var took = new double[1];
        yield return U74SwitchOn(c, s, a, U74Back, took);
        c.Check(took[0] >= 0 && took[0] <= U74Second, "«New physics» on the back hair: the status line and the instance within 1 s (" + U74G(took[0]) + " s; '"
            + s.Q<Label>("chains-section-hair-back-status")?.text + "')");
        var ch = U74Inst(c, a);
        c.Check(ch != null && ch.Particles > 0 && ch.Chains.All(x => x.Foundation), "the instance stands with particles (" + ch?.Particles + "), the part's game chains are off");
        c.Check(U74Undos(c) == undos + 1 && c.UndoLabel == OpLabels.HairPhysics, "one entry «Hair physics» (" + (U74Undos(c) - undos) + ", " + c.UndoLabel + ")");
        c.Check(s.Q<SegmentedButtons>("chains-section-hair-back-switch")?.Index == 1, "the switch shows «New physics»");
        double diff = 0, first = -1;
        sw.Restart();
        while (sw.Elapsed.TotalSeconds < U74Second)
        {
            double d = (U74Local(c, a, tipA) - U74Local(c, b, tipB)).magnitude;
            diff = Math.Max(diff, d);
            if (first < 0 && d > Math.Max(0.01, 3 * control)) first = sw.Elapsed.TotalSeconds;
            yield return null;
        }
        c.Check(diff > Math.Max(0.01, 3 * control), $"in dance_00 the back hair tip differs from its twin's on the game's chains by {U74G(diff)} within 1 s (bar > 0.01 and > 3 x {U74G(control)}; first at {U74G(first)} s)");
    }

    // ---------------------------------------------------------------- U74-2 (IQ2)

    static IEnumerator U74Compare(Ctx c)
    {
        var ids = new List<string>();
        yield return U74Fresh(c, 1, ids);
        if (ids.Count < 1) yield break;
        string a = ids[0];
        var sec = new ChainsSection[1];
        yield return U74OpenSection(c, sec);
        var took = new double[1];
        yield return U74SwitchOn(c, sec[0], a, U74Back, took);
        var ch = U74Inst(c, a);
        if (!U74Ok(c, ch != null, "Present: the back hair under new physics")) yield break;
        var chains = ch.Chains.ToList();
        var open = sec[0].Q<Button>("chains-section-hair-back-open");
        var ok = new bool[1];
        yield return U74Click(c, open, ok);
        yield return PlayModeHarness.WaitFrames(4);
        var p = ChainsPanel.Current;
        c.Check(ok[0] && p != null && ChainsUiModule.PanelShown(c.Ui) && p.Node == a && p.Part == U74Back, "«Open in panel» shows the panel at the back hair (" + p?.Part + ")");
        if (p == null) yield break;
        var cmp = p.Q<Toggle>("chains-compare");
        int undos = U74Undos(c);
        string file0 = c.Ui.Model.File?.ToString();
        var w = new double[1];
        yield return U74Click(c, cmp, ok);
        yield return U74Within(() => ch.ShowGame && chains.All(x => !x.Foundation && x.Active), w);
        c.Check(w[0] >= 0 && w[0] <= U74Second, "«Compare with the game's swing» on: the part's game chains run within 1 s (" + U74G(w[0]) + " s, " + chains.Count(x => x.Active) + " of " + chains.Count + " active)");
        // the panel reads every frame it is dirty, the section's rows four times a second: both within the one-second rule
        string showing = c.Ui.L10n.Get("chains.compare.on");
        yield return U74Within(() => p.Q("chains-compare-on")?.resolvedStyle.display == DisplayStyle.Flex && sec[0].Q<Label>("chains-section-hair-back-status")?.text == showing, w);
        c.Check(w[0] >= 0 && w[0] <= U74Second, "the panel and the row say «Showing the game's swing» within 1 s (" + U74G(w[0]) + " s)");
        c.Check(U74Undos(c) == undos && !c.Ui.Session.Commands.UndoList.Any(x => x.Label == OpLabels.HairPhysics && U74Undos(c) > undos), "no history entry (" + (U74Undos(c) - undos) + ")");
        yield return U74Click(c, cmp, ok);
        yield return U74Within(() => !ch.ShowGame && chains.All(x => x.Foundation), w);
        c.Check(w[0] >= 0 && w[0] <= U74Second, "off: the new physics again within 1 s (" + U74G(w[0]) + " s)");
        c.Check(U74Undos(c) == undos, "still no entry");
    }

    // ---------------------------------------------------------------- U74-3 (IQ3)

    static IEnumerator U74Stiffness(Ctx c)
    {
        var ids = new List<string>();
        yield return U74Fresh(c, 2, ids);
        if (ids.Count < 2) yield break;
        string a = ids[0], b = ids[1];
        var sec = new ChainsSection[1];
        yield return U74OpenSection(c, sec);
        var took = new double[1];
        yield return U74SwitchOn(c, sec[0], a, U74Stiff, took);
        c.Ui.Ops.Select(new[] { b });
        yield return PlayModeHarness.WaitFrames(5);
        yield return U74OpenSection(c, sec);
        yield return U74SwitchOn(c, sec[0], b, U74Stiff, took);
        c.Ui.Ops.Select(new[] { a });
        yield return PlayModeHarness.WaitFrames(5);
        var chA = U74Inst(c, a, U74Stiff);
        var chB = U74Inst(c, b, U74Stiff);
        if (!U74Ok(c, chA != null && chB != null, "Present: both twins' front hair under new physics")) yield break;
        c.Check(U74Dance(c, ids), "Present: dance_00 on both from the same frame");
        var pp = new ChainsPanel[1];
        yield return U74ShowPanel(c, a, U74Stiff, pp);
        var p = pp[0];
        var row = p?.Numbers.FirstOrDefault(x => x.Value == ClothValues.Shape);
        if (!U74Ok(c, p != null && p.Node == a && row != null, "Present: the panel's «Stiffness» of BR-Chan A's front hair")) yield break;
        yield return PlayModeHarness.WaitRealtime(1.0);
        var tipA = U74TipBone(chA);
        var tipB = tipA ? U74Find(c.App.Runtime.FindChara(b).Root.transform, tipA.name) : null;
        if (!U74Ok(c, tipA && tipB, "Present: the tip bone on both")) yield break;
        // the swing: the spread of the tip in the frame of its chain root's parent (the animated bone the chain hangs from; since K10 the port turns the root
        // bone itself by HS2's root rule, so the root's own frame turns with the swing), the stiff twin against the other over the same 1 s of the same dance
        Transform rootBoneA = null;
        int tipChain = -1;
        for (int k = 0; k < chA.BoneCount; k++) if (chA.Bone(k) == tipA) tipChain = chA.ChainOf(k);
        for (int k = 0; k < chA.BoneCount && !rootBoneA; k++) if (chA.ChainOf(k) == tipChain && chA.IsRoot(k)) rootBoneA = chA.Bone(k);
        var rootBoneB = U74Find(c.App.Runtime.FindChara(b).Root.transform, rootBoneA ? rootBoneA.name : "");
        int undos = U74Undos(c);
        yield return U74Drag(c, row.Slider, ClothValues.MaxShape);
        var e = c.Ui.Ops.ClothBlock(a)?.FindChain(U74Stiff, chA.Entry?.Ref ?? "");
        double shape = ClothValues.Chain(e?.Values).Shape;
        c.Check(Math.Abs(shape - ClothValues.MaxShape) < 1e-3, "«Stiffness» dragged to the end: shape " + U74G(shape));
        c.Check(U74Undos(c) == undos + 1 && c.UndoLabel == OpLabels.HairPhysics, "one entry «Hair physics» for the drag (" + (U74Undos(c) - undos) + ", " + c.UndoLabel + ")");
        // the swing: the spread of the tip's chain's deepest particle (a virtual tip moves; the bones before it only turn) in the frame of its chain root bone's
        // PARENT, the stiff twin against the other over the same 1 s of the same dance (the lead's ruling of 2026-11-18 13:0x: since K10 the port turns the root
        // bone by HS2's root rule, so the root's own frame turns with the swing and leaves only the bend at the second joint; the parent is animated and
        // never written by the port). The root-frame numbers are printed beside (INFO)
        var pa = new List<Vector3>();
        var pb = new List<Vector3>();
        var ra = new List<Vector3>();
        var rb = new List<Vector3>();
        int rootK = -1, deepK = -1;
        for (int k = 0; k < chA.BoneCount; k++)
            if (chA.ChainOf(k) == tipChain) { if (chA.IsRoot(k)) rootK = k; else if (deepK < 0 || chA.LocalIndex(k) > chA.LocalIndex(deepK)) deepK = k; }
        if (!U74Ok(c, rootK >= 0 && deepK >= 0 && rootBoneA && rootBoneB, "Present: the tip's chain's root and deepest particle (" + rootK + ", " + deepK + ")")) yield break;
        var frameA = rootBoneA.parent;
        var frameB = rootBoneB.parent;
        if (!U74Ok(c, frameA && frameB, "Present: the chain root's parent on both (" + (frameA ? frameA.name : "none") + ")")) yield break;
        var xa = new Vector3[chA.Particles];
        var xb = new Vector3[chB.Particles];
        var sw = Stopwatch.StartNew();
        double t0 = c.App.Runtime.Clock.Time;
        while (sw.Elapsed.TotalSeconds < U74Second)
        {
            if (chA.ReadPositions(xa) > deepK && chB.ReadPositions(xb) > deepK)
            {
                pa.Add(frameA.InverseTransformPoint(xa[deepK]));
                pb.Add(frameB.InverseTransformPoint(xb[deepK]));
                ra.Add(rootBoneA.InverseTransformPoint(xa[deepK]));
                rb.Add(rootBoneB.InverseTransformPoint(xb[deepK]));
            }
            yield return null;
        }
        double spreadA = U74Spread(pa), spreadB = U74Spread(pb);
        c.Info($"U74-3 the same samples in the chain root bone's own frame (the frame before the lead's ruling of 13:0x): the stiff {U74G(U74Spread(ra))} against " +
               $"{U74G(U74Spread(rb))}; the judged frame is the root's parent {frameA.name}");
        c.Check(pa.Count > 10 && spreadB > 1e-4 && spreadA < spreadB, $"in dance_00 the stiff front hair swings less than its twin's within 1 s of the drag: the tip's spread {U74G(spreadA)} against {U74G(spreadB)} ({pa.Count} frames, {U74G(c.App.Runtime.Clock.Time - t0)} s of scene time)");
    }

    /// <summary>The largest distance of a set of points from their mean.</summary>
    static double U74Spread(List<Vector3> l)
    {
        if (l.Count == 0) return 0;
        var m = Vector3.zero;
        foreach (var v in l) m += v;
        m /= l.Count;
        double s = 0;
        foreach (var v in l) s = Math.Max(s, (v - m).magnitude);
        return s;
    }

    // ---------------------------------------------------------------- U74-4 (IQ4)

    /// <summary>The largest angle (degrees) between the part's strands now (chain root to its deepest particle) and <paramref name="before"/>.</summary>
    static double U74Tilt(ChainInstance ch, Dictionary<int, Vector3> before)
    {
        double worst = 0;
        foreach (var kv in U74Strands(ch))
            if (before.TryGetValue(kv.Key, out var v0) && v0.sqrMagnitude > 1e-8 && kv.Value.sqrMagnitude > 1e-8) worst = Math.Max(worst, Vector3.Angle(v0, kv.Value));
        return worst;
    }

    /// <summary>Per chain of the instance: its root particle to its deepest particle, in world space.</summary>
    static Dictionary<int, Vector3> U74Strands(ChainInstance ch)
    {
        var d = new Dictionary<int, Vector3>();
        if (ch == null || ch.Particles == 0) return d;
        var pos = new Vector3[ch.Particles];
        int n = Math.Min(ch.ReadPositions(pos), ch.BoneCount);
        var rootOf = new Dictionary<int, int>();
        var deep = new Dictionary<int, (int k, int local)>();
        for (int k = 0; k < n; k++)
        {
            int ci = ch.ChainOf(k);
            if (ch.IsRoot(k)) rootOf[ci] = k;
            int loc = ch.LocalIndex(k);
            if (!deep.TryGetValue(ci, out var x) || loc > x.local) deep[ci] = (k, loc);
        }
        foreach (var kv in deep)
            if (rootOf.TryGetValue(kv.Key, out int r) && kv.Value.k != r) d[kv.Key] = pos[kv.Value.k] - pos[r];
        return d;
    }

    static IEnumerator U74Wind(Ctx c)
    {
        var ids = new List<string>();
        yield return U74Fresh(c, 1, ids);
        if (ids.Count < 1) yield break;
        string a = ids[0];
        var sec = new ChainsSection[1];
        yield return U74OpenSection(c, sec);
        var took = new double[1];
        yield return U74SwitchOn(c, sec[0], a, U74Back, took);
        var ch = U74Inst(c, a);
        if (!U74Ok(c, ch != null, "Present: the back hair under new physics")) yield break;
        yield return PlayModeHarness.WaitRealtime(1.0);
        var before = U74Strands(ch);
        c.Check(before.Count > 0, "Present: the back hair's strands (" + before.Count + ")");
        // the Scene panel's section «Wind»
        c.Ui.Shell.ShowPanel("scene");
        yield return PlayModeHarness.WaitFrames(4);
        var scene = c.Ui.Shell.PanelRoot("scene");
        var fold = scene?.Q<Foldout>("section-" + InspectorSchemas.WindSection);
        if (!U74Ok(c, fold != null, "the Scene panel holds the section «Wind»")) yield break;
        var effects = scene.Q<Foldout>("section-effects");
        var charaLight = scene.Q<Foldout>("section-charaLight");
        var scroll = fold.parent;
        c.Check(effects != null && charaLight != null && scroll.IndexOf(fold) == scroll.IndexOf(effects) + 1 && scroll.IndexOf(charaLight) == scroll.IndexOf(fold) + 1,
            "it stands after «Effects», before «Chara light»");
        var on = fold.Q<Toggle>(SceneWindSection.Prefix + "-on");
        c.Check(on != null && !on.value && ChainsCalls.Wind(c.Ui).Speed == 0f, "Present: the switch «Wind» off, the scene's wind at 0");
        int undos = U74Undos(c);
        var ok = new bool[1];
        var w = new double[1];
        double tilt = 0;
        yield return U74Click(c, on, ok);
        var sw = Stopwatch.StartNew();
        yield return U74Within(() => { tilt = Math.Max(tilt, U74Tilt(ch, before)); return tilt >= 10.0; }, w);
        var wind = ChainsCalls.Wind(c.Ui);
        c.Check(Math.Abs(wind.Speed - ClothValues.WindSwitchSpeed) < 1e-4, "«Wind» on: the scene's wind at 3 m/s (" + U74G(wind.Speed) + " units/s)");
        c.Check(U74Undos(c) == undos + 1 && c.UndoLabel == OpLabels.HairWind, "one entry «Wind» (" + (U74Undos(c) - undos) + ", " + c.UndoLabel + ")");
        c.Check(w[0] >= 0 && w[0] <= U74Second, "a back hair tip tilts >= 10 degrees within 1 s (" + U74G(w[0]) + " s; the largest tilt " + U74G(tilt) + " degrees)");
        c.Check(on.value && fold.Q(SceneWindSection.Prefix + "-off")?.resolvedStyle.display == DisplayStyle.None, "the switch shows on, the off note is gone");
        yield return U74Click(c, on, ok);
        double back = 999;
        yield return PlayModeHarness.WaitRealtime(2.0);
        back = U74Tilt(ch, before);
        c.Check(ChainsCalls.Wind(c.Ui).Speed == 0f && U74Undos(c) == undos + 2, "«Wind» off: the speed 0, a second entry «Wind»");
        c.Check(back < 5.0, "off: the tip back within 5 degrees of its place before the wind after 2 s (" + U74G(back) + ")");
    }

    // ---------------------------------------------------------------- U74-5 (IQ5)

    /// <summary>One stroke of the tool over the part: the view framed on a mid particle of its longest chain, a press there, two moves, a release.</summary>
    static IEnumerator U74Stroke(Ctx c, ChainInstance ch)
    {
        var tip = U74TipBone(ch);
        if (!tip || ch.Particles < 2) yield break;
        var pos = new Vector3[ch.Particles];
        int n = Math.Min(ch.ReadPositions(pos), ch.BoneCount);
        int mid = -1;
        int ci = -1;
        for (int k = 0; k < n; k++) if (ch.Bone(k) == tip) ci = ch.ChainOf(k);
        var ofChain = Enumerable.Range(0, n).Where(k => ch.ChainOf(k) == ci && !ch.IsRoot(k)).ToList();
        if (ofChain.Count > 0) mid = ofChain[ofChain.Count / 2];
        if (mid < 0) yield break;
        var root = ch.Owner?.R?.Root;
        float yaw = root ? root.transform.eulerAngles.y : 0f;
        var cc = c.Ui.Viewport.Camera;
        cc.SetView(pos[mid], new Vector3(10f, yaw, 0f), 10f, 30f);   // from behind the character, 1 m away
        cc.Flush();
        yield return PlayModeHarness.WaitFrames(4);
        ch.ReadPositions(pos);
        Vector2 at = c.Ui.Viewport.Gizmo.ToPanel(pos[mid]);
        U74Pointer(c, "down", at);
        yield return PlayModeHarness.WaitFrames(3);
        U74Pointer(c, "move", at + new Vector2(2f, 3f));
        yield return PlayModeHarness.WaitFrames(3);
        U74Pointer(c, "move", at + new Vector2(4f, 6f));
        yield return PlayModeHarness.WaitFrames(3);
        U74Pointer(c, "up", at + new Vector2(4f, 6f));
        yield return PlayModeHarness.WaitFrames(3);
    }

    /// <summary>The particles of the entry's paint whose value of <paramref name="channel"/> is painted.</summary>
    static int U74Painted(ClothChainEntry e, string channel)
    {
        int n = 0;
        if (e?.Paint == null) return 0;
        int un = channel == ClothPaintedChain.AngleName ? ClothPaintedChain.UnpaintedAngle : ClothPaintedChain.UnpaintedShape;
        foreach (var kv in e.Paint)
        {
            var a = kv.Value?.Get(channel);
            if (a != null) n += a.Count(v => v != un);
        }
        return n;
    }

    static IEnumerator U74Paint(Ctx c)
    {
        var ids = new List<string>();
        yield return U74Fresh(c, 1, ids);
        if (ids.Count < 1) yield break;
        string a = ids[0];
        var sec = new ChainsSection[1];
        yield return U74OpenSection(c, sec);
        var took = new double[1];
        yield return U74SwitchOn(c, sec[0], a, U74Back, took);
        var ch = U74Inst(c, a);
        if (!U74Ok(c, ch != null, "Present: the back hair under new physics")) yield break;
        var pp = new ChainsPanel[1];
        yield return U74ShowPanel(c, a, U74Back, pp);
        var p = pp[0];
        if (!U74Ok(c, p != null && p.Part == U74Back, "Present: the panel at the back hair")) yield break;
        var ok = new bool[1];
        yield return U74Click(c, p.Q<Button>("chains-mode-" + ChainsCalls.ModeShape), ok);
        var tool = p.Tool;
        c.Check(tool != null && c.Ui.Tools.Current == tool && tool.Mode == ChainsCalls.ModeShape && tool.Brush == ChainsCalls.BrushHarder,
            "«Paint stiffness» begins the tool (brush «Stiffer»); the hint '" + p.Q<Label>("chains-paint-hint")?.text + "'");
        if (tool == null) yield break;
        c.Check(c.Ui.Tools.HintText == c.Ui.L10n.Get(ChainTool.HintKey), "the status line's hint is the tool's");
        yield return PlayModeHarness.WaitFrames(5);
        // the batch Editor's view does not draw by itself: the overlay is drawn by hand each frame (as DrapeTest DD12)
        var log0 = new U74DrawLog();
        tool.Draw(log0);
        c.Check(tool.DrawnDots > 0 && log0.Markers == tool.DrawnDots, "Present: the overlay draws the back hair's dots (" + tool.DrawnDots + ") and lines (" + tool.DrawnLines + "; issued " + log0.Lines + " lines, " + log0.Markers + " markers)");
        double digest0 = tool.ColourDigest;
        int undos = U74Undos(c);
        yield return U74Stroke(c, ch);
        var e = c.Ui.Ops.ClothBlock(a)?.FindChain(U74Back, ch.Entry?.Ref ?? "");
        int painted = U74Painted(e, ClothPaintedChain.ShapeName);
        int points = 0;
        for (int k = 0; k < ch.BoneCount; k++) if (!ch.IsRoot(k)) points++;
        c.Check(tool.Strokes == 1 && tool.LastPainted > 0 && painted == tool.LastPainted, "one stroke at the default brush (" + U74G(ChainsToolValues.Radius) + " units) along BR-Chan's back hair paints "
            + tool.LastPainted + " of its " + points + " points (bar > 0; the entry holds " + painted + "; claimed " + tool.Claimed + ", not claimed " + tool.Refused + ")");
        c.Check(U74Undos(c) == undos + 1 && c.UndoLabel == OpLabels.HairPaintShape, "one entry «Paint hair stiffness» (" + (U74Undos(c) - undos) + ", " + c.UndoLabel + ")");
        var w = new double[1];
        yield return U74Within(() => { tool.Draw(new U74DrawLog()); return Math.Abs(tool.ColourDigest - digest0) > 1e-3; }, w);
        c.Check(w[0] >= 0 && w[0] <= U74Second, "the overlay's colours change within 1 s (" + U74G(w[0]) + " s; " + U74G(digest0) + " -> " + U74G(tool.ColourDigest) + ")");
        // a press off the chains goes on to the camera; Esc with no press ends the tool
        int refused = tool.Refused;
        var vp = c.Ui.Viewport.Element?.worldBound ?? new Rect();
        U74Pointer(c, "down", new Vector2(vp.xMin + 5f, vp.yMin + 5f));
        yield return PlayModeHarness.WaitFrames(2);
        U74Pointer(c, "up", new Vector2(vp.xMin + 5f, vp.yMin + 5f));
        yield return PlayModeHarness.WaitFrames(2);
        c.Check(tool.Refused == refused + 1 && tool.Strokes == 1 && U74Undos(c) == undos + 1, "a press far from the chains is not claimed and paints nothing");
        UiCommands.Send(c.Host, new JObject { ["type"] = "key", ["key"] = "Escape", ["phase"] = "press" }, out _);
        yield return PlayModeHarness.WaitFrames(3);
        c.Check(!c.Ui.Tools.Running && p.Tool == null, "Esc ends the tool");
    }

    // ---------------------------------------------------------------- U74-6 (IQ6)

    static IEnumerator U74Game(Ctx c)
    {
        var ids = new List<string>();
        yield return U74Fresh(c, 1, ids);
        if (ids.Count < 1) yield break;
        string a = ids[0];
        var sec = new ChainsSection[1];
        yield return U74OpenSection(c, sec);
        var took = new double[1];
        yield return U74SwitchOn(c, sec[0], a, U74Back, took);
        var ch = U74Inst(c, a);
        if (!U74Ok(c, ch != null, "Present: the back hair under new physics")) yield break;
        var chains = ch.Chains.ToList();
        yield return PlayModeHarness.WaitRealtime(0.5);
        int undos = U74Undos(c);
        var ok = new bool[1];
        var w = new double[1];
        yield return U74Click(c, sec[0].Q<Button>("chains-section-hair-back-game"), ok);
        yield return U74Within(() => U74Inst(c, a) == null && chains.Count > 0 && chains.All(x => !x.Foundation && x.Active), w);
        c.Check(w[0] >= 0 && w[0] <= U74Second, "«Game»: the part's game chains run again within 1 s and the instance goes (" + U74G(w[0]) + " s; " + chains.Count(x => x.Active) + " of " + chains.Count + " active)");
        c.Check(U74Undos(c) == undos + 1 && c.UndoLabel == OpLabels.HairPhysics, "one entry «Hair physics» (" + (U74Undos(c) - undos) + ", " + c.UndoLabel + ")");
        yield return PlayModeHarness.WaitFrames(12);
        var status = sec[0].Q<Label>("chains-section-hair-back-status");
        c.Check(sec[0].Q<SegmentedButtons>("chains-section-hair-back-switch")?.Index == 0 && status != null && status.resolvedStyle.display == DisplayStyle.None, "the switch shows «Game», no status line");
        c.Check(c.Ui.Ops.ClothBlock(a)?.FindChain(U74Back) == null, "the entry is gone from the block");
    }

    // ---------------------------------------------------------------- U74-7 (IQ7)

    static IEnumerator U74Accessory(Ctx c)
    {
        var ids = new List<string>();
        yield return U74Fresh(c, 1, ids);
        if (ids.Count < 1) yield break;
        string a = ids[0];
        var accs = U74Part(c).Worn(a)?.Where(p => p.Chains > 0 && ClothPartKeys.KindOf(p.Part) == ClothPartKeys.Kind.Accessory).Select(p => p.Part).Distinct().ToList() ?? new List<string>();
        if (!U74Ok(c, accs.Count > 0, "Present: BR-Chan wears accessories with chains (" + string.Join(", ", accs) + ")")) yield break;
        var sec = new ChainsSection[1];
        yield return U74OpenSection(c, sec);
        var took = new double[1];
        string acc = accs[0];
        yield return U74SwitchOn(c, sec[0], a, acc, took);
        var ch = U74Inst(c, a, acc);
        c.Check(ch != null && ch.Strands.Count == 1 && ch.Neighbours.Rule == ChainNeighbourRule.None && ch.Findings.Contains(ChainFindings.NoNeighbours),
            "Present: " + acc + " under new physics, one strand, no neighbours (" + ch?.Strands.Count + " strands, " + ch?.Neighbours?.Rule + ")");
        var pp = new ChainsPanel[1];
        yield return U74ShowPanel(c, a, acc, pp);
        yield return PlayModeHarness.WaitFrames(12);
        var l = pp[0]?.Q<Label>("chains-finding-noNeighbours");
        c.Check(l != null && l.text == c.Ui.L10n.Get("chains.finding.noNeighbours") && l.resolvedStyle.display == DisplayStyle.Flex,
            "the panel says «" + c.Ui.L10n.Get("chains.finding.noNeighbours") + "» (" + (l?.text ?? "no line") + ")");
        var back = sec[0].Q<Button>("chains-section-hair-back-new");
        c.Check(back != null, "Present: the back hair's row");
        yield return U74SwitchOn(c, sec[0], a, U74Back, took);
        yield return U74ShowPanel(c, a, U74Back, pp);
        yield return PlayModeHarness.WaitFrames(12);
        c.Check(pp[0]?.Q("chains-finding-noNeighbours") == null, "the back hair (neighbours found: " + U74Inst(c, a)?.Neighbours?.Rule + ") says nothing of it");
    }

    // ---------------------------------------------------------------- U74-8 (IQ8)

    static IEnumerator U74Strings(Ctx c)
    {
        var t = L10n.Table;
        var keys = t.Keys.Where(k => k.StartsWith("chains.", StringComparison.Ordinal) || k == "panel.chains" || k == "action.chains.panel" || k == "drape.sharedBones"
            || k == "history.hair.paintShape" || k == "history.hair.paintAngle" || k == "history.hair.wind" || k == "history.hair.neighbors").ToList();
        var bad = keys.Where(k => L10nTable.CoreLanguages.Any(lang => string.IsNullOrEmpty(t.Cell(k, lang)))).ToList();
        c.Check(keys.Count == 70 && bad.Count == 0, "every key of #U74 has en, ja and zh-Hans cells (" + keys.Count + " keys; missing " + string.Join(", ", bad) + ")");
        var findings = ChainsCalls.FindingIds.Where(id => !t.Has("chains.finding." + ChainsCalls.FindingTag(id))).ToList();
        c.Check(findings.Count == 0 && ChainsCalls.FindingIds.Length == 11, "a sentence for every finding of 18.3 and hair.riding (" + ChainsCalls.FindingIds.Length + " ids; missing "
            + string.Join(", ", findings) + ")");
        yield break;
    }

    // ---------------------------------------------------------------- U74-9 (IQ9)

    static IEnumerator U74SaveUndo(Ctx c)
    {
        var ids = new List<string>();
        yield return U74Fresh(c, 1, ids);
        if (ids.Count < 1) yield break;
        string a = ids[0];
        var ui = c.Ui;
        int undos0 = U74Undos(c);
        var sec = new ChainsSection[1];
        yield return U74OpenSection(c, sec);
        var took = new double[1];
        yield return U74SwitchOn(c, sec[0], a, U74Back, took);
        var ch = U74Inst(c, a);
        if (!U74Ok(c, ch != null, "Present: the back hair under new physics")) yield break;
        string itemRef = ch.Entry?.Ref ?? "";
        var pp = new ChainsPanel[1];
        yield return U74ShowPanel(c, a, U74Back, pp);
        var p = pp[0];
        var row = p?.Numbers.FirstOrDefault(x => x.Value == ClothValues.Shape);
        if (!U74Ok(c, row != null, "Present: «Stiffness»")) yield break;
        yield return U74Drag(c, row.Slider, ClothValues.MaxShape);
        var ok = new bool[1];
        yield return U74Click(c, p.Q<Button>("chains-mode-" + ChainsCalls.ModeShape), ok);
        yield return U74Stroke(c, ch);
        p.EndTool();
        var on = p.Q<Toggle>("chains-wind-on");
        yield return U74Click(c, on, ok);
        yield return PlayModeHarness.WaitFrames(3);
        var labels = ui.Session.Commands.UndoList.Take(U74Undos(c) - undos0).Select(x => x.Label).Reverse().ToList();
        c.Check(labels.SequenceEqual(new[] { OpLabels.HairPhysics, OpLabels.HairPhysics, OpLabels.HairPaintShape, OpLabels.HairWind }),
            "four entries through the UI: " + string.Join(", ", labels));
        ClothChainEntry E() => ui.Ops.ClothBlock(a)?.FindChain(U74Back, itemRef);
        bool Shaped() => Math.Abs(ClothValues.Chain(E()?.Values).Shape - ClothValues.MaxShape) < 1e-3;
        int Painted() => U74Painted(E(), ClothPaintedChain.ShapeName);
        bool Wind() => ChainsCalls.Wind(ui).Speed == ClothValues.WindSwitchSpeed;
        int painted = Painted();
        c.Check(E() != null && Shaped() && painted > 0 && Wind(), "Present: the entry, shape 4, " + painted + " painted particles, the wind on");
        // each step undone through edit.undo, newest first, then redone
        var w = new double[1];
        ui.Registry.Run(ActionIds.Undo, "test");
        yield return PlayModeHarness.WaitFrames(3);
        c.Check(!Wind() && ChainsCalls.Wind(ui).Speed == 0f && Painted() == painted && Shaped(), "edit.undo 1: the wind off, the rest kept");
        ui.Registry.Run(ActionIds.Undo, "test");
        yield return PlayModeHarness.WaitFrames(3);
        c.Check(Painted() == 0 && Shaped() && E() != null, "edit.undo 2: the stroke's paint gone, the value kept");
        ui.Registry.Run(ActionIds.Undo, "test");
        yield return PlayModeHarness.WaitFrames(3);
        c.Check(E() != null && Math.Abs(ClothValues.Chain(E()?.Values).Shape - ClothValues.DefaultShape) < 1e-6, "edit.undo 3: «Stiffness» back at its default");
        ui.Registry.Run(ActionIds.Undo, "test");
        yield return U74Within(() => U74Inst(c, a) == null, w);
        c.Check(E() == null && w[0] >= 0 && w[0] <= U74Second, "edit.undo 4: the entry gone, the instance within 1 s (" + U74G(w[0]) + " s)");
        for (int k = 0; k < 4; k++)
        {
            ui.Registry.Run(ActionIds.Redo, "test");
            yield return PlayModeHarness.WaitFrames(3);
        }
        yield return U74Within(() => U74Inst(c, a) != null, w);
        c.Check(E() != null && Shaped() && Painted() == painted && Wind() && U74Inst(c, a) != null, "edit.redo x 4: the four steps back");
        // saved and loaded through the File actions
        object res;
        ui.Registry.RunWith(ActionIds.FileSaveAs, new ActionInvocation { Source = "test", Args = new Dictionary<string, object> { ["name"] = "u74_chains" } }, out res);
        string path = res as string;
        c.Check(path != null && File.Exists(path), "saved through file.saveAs (" + res + ")");
        if (path == null) yield break;
        yield return NewScene(c);
        c.Check(ui.Model.Find(a) == null && ChainsCalls.Wind(ui).Speed == 0f, "a new scene: no character, no wind");
        SceneFiles.Current.Load(path);
        var ok2 = new bool[1];
        yield return WaitFor(() => U74Inst(c, a) != null, 120, ok2);
        c.Check(ok2[0] && E() != null && Shaped() && Painted() == painted && Wind(), "loaded: the back hair under new physics, shape 4, the paint (" + Painted() + "), the wind on");
        yield return NewScene(c);
        try { File.Delete(path); } catch (Exception) { }
    }

    // ---------------------------------------------------------------- U74-10 (spec 13: the pieces a still drape stops)

    /// <summary>The Drape panel's row of a garment of <paramref name="part"/> (its renderer named or not): its index, -1 when not listed.</summary>
    static int U74DrapeRow(DrapePanel p, string part, Func<string, bool> renderer)
    {
        if (p == null) return -1;
        for (int i = 0; i < p.Garments.Count; i++)
            if (ClothPartKeys.Same(p.Garments[i].Part, part) && renderer(p.Garments[i].Renderer)) return i;
        return -1;
    }

    static IEnumerator U74DrapeShared(Ctx c)
    {
        const string shared = "o_top_h2main_2_b_a";
        var ids = new List<string>();
        yield return U74Fresh(c, 1, ids);
        if (ids.Count < 1) yield break;
        string a = ids[0];
        bool autoBake = DrapePanel.AutoBake;
        DrapePanel.AutoBake = true;
        var p = DrapeUiModule.Show(c.Ui);
        yield return PlayModeHarness.WaitFrames(6);
        if (!U74Ok(c, p != null && p.Node == a, "Present: the Drape panel on BR-Chan")) { DrapePanel.AutoBake = autoBake; yield break; }
        // the top's visible renderer (not a hidden half) other than the one the line names
        int top = -1;
        for (int i = 0; i < p.Garments.Count && top < 0; i++)
            if (ClothPartKeys.Same(p.Garments[i].Part, "clothes:top") && p.Garments[i].Renderer != shared && p.Garments[i].State == StudioOps.DrapeStateNotCloth) top = i;
        string topRenderer = top >= 0 ? p.Garments[top].Renderer : null;
        int sharedRow = U74DrapeRow(p, "clothes:top", r => r == shared);
        if (!U74Ok(c, top >= 0 && sharedRow >= 0, "Present: the panel lists the top's renderers, " + shared + " among them (" + string.Join(", ", p.Garments.Select(g => g.Part + "/" + g.Renderer)) + ")"))
        { DrapePanel.AutoBake = autoBake; yield break; }
        c.Check(p.Query<Label>().Where(l => l.name.EndsWith("-shared", StringComparison.Ordinal)).ToList().Count == 0, "before any cloth: no garment row has the line");
        var ok = new bool[1];
        yield return U74Click(c, p.Q<Button>("drape-garment-" + top), ok);
        yield return U74Click(c, p.Q<Button>("drape-make"), ok);
        // the line comes with the garment's cloth instance (a field bake first: real time)
        Label line = null;
        yield return WaitFor(() => (line = p.Q<Label>("drape-garment-" + U74DrapeRow(p, "clothes:top", r => r == topRenderer) + "-shared")) != null, 120, ok);
        c.Info("U74-10 made cloth: " + topRenderer + "; the top's rows now: " + string.Join(", ", p.Garments.Where(g => ClothPartKeys.Same(g.Part, "clothes:top")).Select(g => g.Renderer + "=" + g.State)));
        // (U-2) the line names only what the user can see: the hidden half of the top is left out
        var hiddenNames = new List<string>();
        var named = ChainsCalls.SharedBonesNames(c.Ui, a, "clothes:top", hiddenNames);
        string want = c.Ui.L10n.Format("drape.sharedBones", shared);
        c.Check(line != null && line.text == want, "the top made cloth by «Make cloth»: the panel's line «" + (line?.text ?? "none") + "» names exactly " + shared + " (named "
            + string.Join(", ", named) + "; left out as hidden: " + string.Join(", ", hiddenNames) + ")");
        var sec = new ChainsSection[1];
        yield return U74OpenSection(c, sec);
        c.Ui.Shell.FocusPanel("inspector");
        yield return PlayModeHarness.WaitFrames(3);
        var root = c.Ui.Shell.PanelRoot("inspector");
        var ds = (root as InspectorPanel ?? root?.Q<InspectorPanel>())?.Q<DrapeSection>();
        if (ds != null && !ds.Fold.value) { ds.Fold.value = true; yield return PlayModeHarness.WaitFrames(4); }
        var sline = ds?.Query<Label>().Where(l => l.name.StartsWith("drape-section-row-", StringComparison.Ordinal) && l.name.EndsWith("-shared", StringComparison.Ordinal)).First();
        c.Check(sline != null && sline.text == want, "the State tab's «Cloth» says the same («" + (sline?.text ?? "none") + "»)");
        if (ds != null) ds.Fold.value = false;
        // a cloth garment whose part holds no chain: no line
        p = DrapeUiModule.Show(c.Ui);
        yield return PlayModeHarness.WaitFrames(4);
        int bottom = U74DrapeRow(p, "clothes:bottom", r => true);
        if (U74Ok(c, bottom >= 0, "Present: the panel lists the bottom"))
        {
            yield return U74Click(c, p.Q<Button>("drape-garment-" + bottom), ok);
            yield return U74Click(c, p.Q<Button>("drape-make"), ok);
            yield return WaitFor(() => p.Garments.Any(g => ClothPartKeys.Same(g.Part, "clothes:bottom") && g.State == StudioOps.DrapeStateCloth), 120, ok);
            yield return PlayModeHarness.WaitFrames(12);
            int b = U74DrapeRow(p, "clothes:bottom", r => true);
            c.Check(ok[0] && p.Q<Label>("drape-garment-" + b + "-shared") == null && p.Q<Label>("drape-garment-" + U74DrapeRow(p, "clothes:top", r => r == topRenderer) + "-shared") != null,
                "the bottom made cloth (" + p.Garments[b].State + "): no line under it; the top's stays");
        }
        DrapePanel.AutoBake = autoBake;
    }

    // ---------------------------------------------------------------- U74-11 (a toast over a slider)

    /// <summary>Puts <paramref name="t"/> (a toast in the shell's stack) over the panel point <paramref name="p"/>.</summary>
    static void U74Cover(VisualElement t, Vector2 p)
    {
        var sb = t.parent.worldBound;
        t.style.position = Position.Absolute;
        t.style.left = p.x - sb.xMin - 80f;
        t.style.top = p.y - sb.yMin - 17f;
        t.style.width = 160f;
        t.style.height = 34f;
    }

    static IEnumerator U74ToastPass(Ctx c)
    {
        var ids = new List<string>();
        yield return U74Fresh(c, 1, ids);
        if (ids.Count < 1) yield break;
        string a = ids[0];
        var sec = new ChainsSection[1];
        yield return U74OpenSection(c, sec);
        var took = new double[1];
        yield return U74SwitchOn(c, sec[0], a, U74Back, took);
        var ch = U74Inst(c, a);
        if (!U74Ok(c, ch != null, "Present: the back hair under new physics")) yield break;
        string itemRef = ch.Entry?.Ref ?? "";
        var pp = new ChainsPanel[1];
        yield return U74ShowPanel(c, a, U74Back, pp);
        var row = pp[0]?.Numbers.FirstOrDefault(x => x.Value == ClothValues.Shape);
        if (!U74Ok(c, row != null, "Present: the panel's «Stiffness»")) yield break;
        for (var x = row.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is ScrollView sv) sv.ScrollTo(row);
        yield return PlayModeHarness.WaitFrames(3);
        var track = (VisualElement)row.Slider.Slider?.Q("unity-drag-container") ?? row.Slider.Slider;
        if (!U74Ok(c, track != null && track.panel != null, "Present: the slider's track")) yield break;
        var r = track.worldBound;
        var p = new Vector2(r.xMin + r.width * 0.75f, r.center.y);
        float Shape() => ClothValues.Chain(c.Ui.Ops.ClothBlock(a)?.FindChain(U74Back, itemRef)?.Values).Shape;
        bool Under(VisualElement hit, VisualElement e) { for (var x = hit; x != null; x = x.hierarchy.parent) if (x == e) return true; return false; }
        var none = new bool[1];
        yield return WaitFor(() => c.Ui.Toasts.Count == 0, 10, none);   // no toast of an earlier step

        // control: a toast that picks as toasts did before (pickingMode Position, a press dismisses it) eats the press
        var old = c.Ui.Toasts.Show("u74 control toast", ToastKind.Success);
        old.pickingMode = PickingMode.Position;
        old.RegisterCallback<PointerDownEvent>(_ => old.RemoveFromHierarchy());
        U74Cover(old, p);
        yield return PlayModeHarness.WaitFrames(3);
        var hit0 = old.panel?.Pick(p);
        float s0 = Shape();
        int u0 = U74Undos(c);
        U74Pointer(c, "down", p);
        yield return PlayModeHarness.WaitFrames(2);
        U74Pointer(c, "up", p);
        yield return PlayModeHarness.WaitFrames(3);
        c.Check(hit0 == old && Math.Abs(Shape() - s0) < 1e-6 && U74Undos(c) == u0, "control: a toast that picks covers the slider (picked " + (hit0?.name ?? "none")
            + ") and eats the press: «Stiffness» stays " + U74G(Shape()) + ", entries +" + (U74Undos(c) - u0));
        if (old.panel != null) old.RemoveFromHierarchy();

        // the product's toast: the press reaches the slider under it
        var toast = c.Ui.Toasts.Show("u74 toast", ToastKind.Success);
        U74Cover(toast, p);
        yield return PlayModeHarness.WaitFrames(3);
        var hit1 = toast.panel?.Pick(p);
        bool covered = toast.worldBound.Contains(p);
        s0 = Shape();
        u0 = U74Undos(c);
        U74Pointer(c, "down", p);
        yield return PlayModeHarness.WaitFrames(2);
        U74Pointer(c, "up", p);
        yield return PlayModeHarness.WaitFrames(3);
        c.Check(covered && toast.panel != null && Under(hit1, row.Slider), "Present: a fresh toast covers the point of the slider (" + toast.worldBound + " holds " + p + "); the pick there is "
            + (hit1?.name ?? "none") + " of the slider");
        c.Check(Math.Abs(Shape() - s0) > 0.5 && U74Undos(c) == u0 + 1 && c.UndoLabel == OpLabels.HairPhysics, "a press where the toast covers «Stiffness» moves it: "
            + U74G(s0) + " -> " + U74G(Shape()) + ", one entry «" + c.UndoLabel + "»");
    }

    sealed class U74DrawLog : HS2Next.Api.Unity.IToolDraw
    {
        public int Lines, Markers;
        public void Line(Vector3 a, Vector3 b, Color c) => Lines++;
        public void Marker(Vector3 p, float size, Color c) => Markers++;
        public void Label(Vector3 p, string text) { }
    }
}
