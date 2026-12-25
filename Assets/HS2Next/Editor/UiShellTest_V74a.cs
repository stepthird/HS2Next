// UiShellTest.play groups of Phase 7.4a package V (see UiShellTest.cs):
//   TT  toolbar tooltips with the chords: the tooltips of three toolbar buttons read through ui.query (two bound actions, one
//       unbound) in en and ja, after rebinding one of them through the key overlay's record flow (ui.input key) and after
//       clearing its chord; the undo button's tooltip names its chord as well; the key preset is restored at the end.
//   PH  «Physics on / off» (view.physics) of the selected characters: unavailable without a built character in the selection (the View
//       menu's row disabled, ui.action answers unavailable); two characters added through the UI path (ui.action add.female {path});
//       the View menu's row run with a click (ui.input) and through ui.action, read back with chara.motion: off for all, on again; a mixed
//       selection goes all off, then all on; the row's check mark follows a change made by chara.motion (read live); no history entry,
//       the dirty mark unchanged; the viewport menu has the row. The positive control: with the scene paused and a sideways force on the
//       hair chains (pose.chains.set), a dynamic-bone tip (composed from the chain's local transforms) moves over scene.step frames while
//       the physics is on and stays bit-equal while it is off. The flag's reach over a part under «Hair physics» (hair.use, stage 810), measured the same way: its
//       bones stand still at their start pose from the first stepped frame while off and swing again while on. After scene.new the
//       action is unavailable; after scene.load of a scene saved while the physics was off, the loaded character's physics is on and the
//       row's check mark says so.
//   MS  the «Messages» panel: not registered nor built before it is first opened; an older layout.json (the 7.4 default) loads
//       unchanged; FailureText gives the headline per CommandCodes value in en / ja / zh-Hans and leaves another code as it was; two
//       failures caused through the UI path (ui.action add.female with a missing card: bad_args; add.item with a ref not in the list,
//       in ja: not_found) show their toasts, which leave; an info toast (edit.copyTransform) and a finding about a folder (text over
//       100 characters) come in; the panel opened through the View menu's row (ui.input): one panel built, the rows read with ui.query
//       (count, kind, full text, the node link, whose click selects the folder); «Copy» hands the selected row's line to the clipboard
//       writer and «Copy all» every row shown (MessagesPanel.ClipboardWriter replaced for the group, read back in process: the test never
//       reads or writes the machine's clipboard, which a batch Editor without graphics does not reach anyway); the filter hides the
//       info rows; «Clear» empties the log but not the session's findings; a later failure shows again; the findings menu's last entry
//       opens the panel; layout.json lists the panel after it was opened and «Reset layout» keeps it in the bottom region, collapsed;
//       the toast history and the log keep at most 200 entries.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2Next.Motion.DynamicBones;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using HS2Next.UI;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiShellTest
{
    [UnityEditor.InitializeOnLoadMethod]
    static void RegisterV74aGroups()
    {
        if (!Groups.Any(g => g.id == "TT")) Groups.Add(("TT", V4Tooltips));
        if (!Groups.Any(g => g.id == "PH")) Groups.Add(("PH", V4Physics));
        if (!Groups.Any(g => g.id == "MS")) Groups.Add(("MS", V4Messages));
    }

    // ---------------- helpers (in-process bridge calls; the reply lands after the pump's frames)

    static IEnumerator V4Call(Ctx c, object request, JObject[] reply)
    {
        string json = request is string s ? s : JObject.FromObject(request).ToString(Newtonsoft.Json.Formatting.None);
        var t = c.App.Bridge.Execute(json);
        var sw = Stopwatch.StartNew();
        while (!t.IsCompleted && sw.Elapsed.TotalSeconds < 30) yield return PlayModeHarness.WaitFrames(1);
        try { reply[0] = JObject.Parse(t.IsCompleted ? t.Result : "{\"ok\":false,\"code\":\"timeout\"}"); }
        catch (Exception e) { reply[0] = new JObject { ["ok"] = false, ["code"] = "parse", ["error"] = e.Message }; }
    }

    /// <summary>The first element named <paramref name="name"/> as ui.query describes it (null when there is none).</summary>
    static IEnumerator V4Query(Ctx c, string name, JObject[] element)
    {
        var r = new JObject[1];
        yield return V4Call(c, new { cmd = "ui.query", name }, r);
        element[0] = (r[0]?["elements"] as JArray)?.FirstOrDefault() as JObject;
    }

    static string V4Short(JToken t) { string s = t?.ToString(Newtonsoft.Json.Formatting.None) ?? "null"; return s.Length > 300 ? s.Substring(0, 300) + "…" : s; }

    // ---------------- TT: toolbar tooltips with the chords

    static IEnumerator V4Tooltips(Ctx c)
    {
        var ui = c.Ui;
        var q = new JObject[1];
        // tool.move (W), capture.screenshot (F11): bound in the default preset; time.step: unbound
        string[] ids = { ActionIds.ToolMove, ActionIds.CaptureScreenshot, ActionIds.TimeStep };
        c.Check(ui.Keys.PresetName == Keymap.DefaultPreset && ui.Keys.ChordText(ActionIds.ToolMove) == "W" && ui.Keys.ChordText(ActionIds.CaptureScreenshot) == "F11"
            && ui.Keys.ChordText(ActionIds.TimeStep) == "", "TT the default preset binds tool.move to W and capture.screenshot to F11, time.step to nothing");
        var want = new Dictionary<string, string[]>
        {
            ["en"] = new[] { "Move tool (W)", "Screenshot (F11)", "Step one frame" },
            ["ja"] = new[] { "移動ツール (W)", "スクリーンショット (F11)", "コマ送り" },
        };
        foreach (var lang in new[] { "en", "ja" })
        {
            c.Host.SetLanguage(lang, save: false);
            yield return Frames(2);
            for (int i = 0; i < ids.Length; i++)
            {
                yield return V4Query(c, "tb-" + ids[i], q);
                string tip = (string)q[0]?["tooltip"];
                c.Check(tip == want[lang][i], $"TT {lang}: the tooltip of tb-{ids[i]} reads «{want[lang][i]}» ({tip ?? "none"})");
            }
            yield return V4Query(c, "tb-" + ActionIds.Undo, q);
            string undoTip = (string)q[0]?["tooltip"];
            c.Check(undoTip != null && undoTip.EndsWith(" (Ctrl+Z)", StringComparison.Ordinal), $"TT {lang}: the undo button's tooltip ends with its chord ({undoTip ?? "none"})");
        }
        c.Host.SetLanguage("en", save: false);
        yield return Frames(2);

        // rebind tool.move through the key overlay's record flow: Alt+W is added to W
        ui.Registry.Run(ActionIds.HelpKeys, "test");
        yield return Frames(2);
        var ko = KeyOverlay.Open;
        c.Check(ko != null, "TT help.keys opens the key overlay");
        if (ko == null) yield break;
        ko.StartRecording(ActionIds.ToolMove);
        yield return Frames(2);
        yield return V4Call(c, new { cmd = "ui.input", events = new object[] { new { type = "key", key = "W", mods = new[] { "alt" } } }, frames = 2 }, q);
        yield return Frames(1);
        string chords = ui.Keys.ChordText(ActionIds.ToolMove);
        yield return V4Query(c, "tb-" + ActionIds.ToolMove, q);
        string tipRebound = (string)q[0]?["tooltip"];
        c.Check(chords == "W, Alt+W" && tipRebound == "Move tool (W, Alt+W)", $"TT after recording Alt+W the tooltip follows at once: «{tipRebound}» (chords {chords})");
        c.Host.SetLanguage("ja", save: false);
        yield return Frames(2);
        yield return V4Query(c, "tb-" + ActionIds.ToolMove, q);
        c.Check((string)q[0]?["tooltip"] == "移動ツール (W, Alt+W)", "TT ja after the rebinding: " + ((string)q[0]?["tooltip"] ?? "none"));
        c.Host.SetLanguage("en", save: false);
        yield return Frames(2);
        // clear the chords: the plain label
        ko.SetChords(ActionIds.ToolMove, new List<Chord>());
        yield return Frames(1);
        yield return V4Query(c, "tb-" + ActionIds.ToolMove, q);
        string tipCleared = (string)q[0]?["tooltip"];
        c.Check(ui.Keys.ChordText(ActionIds.ToolMove) == "" && tipCleared == "Move tool", $"TT after clearing its chords the tooltip is the label: «{tipCleared}»");
        // the other two did not move
        yield return V4Query(c, "tb-" + ActionIds.CaptureScreenshot, q);
        c.Check((string)q[0]?["tooltip"] == "Screenshot (F11)", "TT the other buttons keep theirs: " + ((string)q[0]?["tooltip"] ?? "none"));
        // back to the preset
        ko.ResetToPreset(ActionIds.ToolMove);
        yield return Frames(1);
        yield return V4Query(c, "tb-" + ActionIds.ToolMove, q);
        c.Check(ui.Keys.ChordText(ActionIds.ToolMove) == "W" && (string)q[0]?["tooltip"] == "Move tool (W)" && ui.Keys.Overrides.Bindings.Count == 0,
            "TT reset to the preset: «" + ((string)q[0]?["tooltip"] ?? "none") + "», overrides " + ui.Keys.Overrides.Bindings.Count);
        while (ui.Dialogs.IsModalOpen) ui.Dialogs.CloseCurrent();
        yield return Frames(2);
        // the key overlay lists every manifest action; those that cannot run now with a character-less scene are listed (information)
        var unavailable = ActionManifest.All.Where(a => a.Kind != ActionKind.Modifier && ui.Registry.Actions.TryGet(a.Id, out var d) && !d.Available).Select(a => a.Id).ToList();
        c.Info("TT actions unavailable in an empty scene (" + unavailable.Count + "): " + string.Join(", ", unavailable));
    }

    // ---------------- PH: «Physics on / off» of the selected characters

    static bool V4HasClass(JObject el, string cls) => (el?["classes"] as JArray)?.Any(x => (string)x == cls) == true;

    static IEnumerator V4OpenViewMenu(Ctx c)
    {
        c.Ui.Shell.Menus.CloseAll();
        Ev(c, new { type = "pointer", target = "tb-view" });
        yield return Frames(2);
    }

    /// <summary>The check mark of a row of an open menu (in-process: ui.query describes the row, not its labels).</summary>
    static string V4Check(Ctx c, string menu, string id) =>
        c.Ui.Shell.Overlay.Q(menu)?.Q("menu-item-" + id)?.Q<Label>(className: "hs-menu__check")?.text;

    /// <summary>Adds the visual female card through the UI path (ui.action add.female {path}) and waits until it is built.</summary>
    static IEnumerator V4AddFemale(Ctx c, string[] id)
    {
        var r = new JObject[1];
        var t = TestTargets.Load();
        string card = TestTargets.Abs(t.visual.female);
        yield return V4Call(c, new { cmd = "ui.action", action = ActionIds.AddFemale, args = new { path = card } }, r);
        id[0] = (string)r[0]?["result"];
        var ok = new bool[1];
        string nid = id[0];
        yield return PlayModeHarness.WaitUntil(() => nid != null && c.Ui.Runtime.FindChara(nid)?.State == RealizationState.Built, 120, ok);
        c.Check(ok[0], "PH a character added through ui.action add.female is built (" + (nid ?? "no id: " + V4Short(r[0])) + ")");
    }

    static IEnumerator V4Motion(Ctx c, object request, JObject[] reply)
    {
        yield return V4Call(c, request, reply);
        if ((bool?)reply[0]?["ok"] != true) c.Info("PH chara.motion: " + V4Short(reply[0]));
    }

    /// <summary>The tip of a chain in the frame of its root bone's parent (the root's own turn included: a chain swings by turning its root),
    /// composed from the local transforms (bit-stable while the locals are).</summary>
    static Vector3 V4Tip(DynamicBoneChain ch)
    {
        Transform tip = null;
        for (int i = ch.ParticleCount - 1; i >= 0 && tip == null; i--) tip = ch.ParticleTransform(i);
        if (tip == null || !ch.Root) return new Vector3(float.NaN, float.NaN, float.NaN);
        var p = Vector3.zero;
        var stop = ch.Root.parent;
        for (var tr = tip; tr != null && tr != stop; tr = tr.parent) p = tr.localPosition + tr.localRotation * Vector3.Scale(tr.localScale, p);
        return p;
    }

    static bool V4Same(Vector3 a, Vector3 b) => a.x.Equals(b.x) && a.y.Equals(b.y) && a.z.Equals(b.z);

    /// <summary>
    /// <paramref name="steps"/> scene.step frames of the paused scene (the chains pushed by the force V4Push set): out[0] = frames whose tips all
    /// equal the previous frame's bit for bit (from frame <paramref name="skip"/> on), out[1] = the largest move of a tip between two frames (m),
    /// out[2] = frames compared. (Moving the character does not excite them: a move in a paused scene carries the chains rigidly.)
    /// </summary>
    static IEnumerator V4Swing(Ctx c, List<DynamicBoneChain> chains, int steps, int skip, double[] res)
    {
        var r = new JObject[1];
        var prev = chains.Select(V4Tip).ToList();
        int same = 0, compared = 0;
        double max = 0;
        for (int s = 0; s < steps; s++)
        {
            yield return V4Call(c, new { cmd = "scene.step", n = 1 }, r);
            var now = chains.Select(V4Tip).ToList();
            if (s >= skip)
            {
                compared++;
                bool all = true;
                for (int k = 0; k < now.Count; k++)
                {
                    if (!V4Same(now[k], prev[k])) all = false;
                    max = Math.Max(max, (now[k] - prev[k]).magnitude);
                }
                if (all) same++;
            }
            prev = now;
        }
        res[0] = same; res[1] = max; res[2] = compared;
    }

    /// <summary>A sideways force on every hair chain of the character (pose.chains.set, one entry each): the swing to watch. out[0] = chains set.</summary>
    static IEnumerator V4Push(Ctx c, string key, int[] count)
    {
        var r = new JObject[1];
        yield return V4Call(c, new { cmd = "pose.chains", key }, r);
        var addrs = (r[0]?["chains"] as JArray)?.Select(x => (string)x["chain"]).Where(a => a != null && a.StartsWith("hair:", StringComparison.Ordinal)).ToList() ?? new List<string>();
        int n = 0;
        foreach (var a in addrs)
        {
            yield return V4Call(c, new { cmd = "pose.chains.set", key, chain = a, force = new[] { 0.01f, 0f, 0f } }, r);
            if ((bool?)r[0]?["ok"] == true) n++;
            else c.Info("PH pose.chains.set " + a + ": " + V4Short(r[0]));
        }
        count[0] = n;
    }

    static IEnumerator V4Physics(Ctx c)
    {
        var ui = c.Ui;
        var q = new JObject[1];
        var r = new JObject[1];
        string Phys = ActionIds.ViewPhysics;
        bool Avail() => ui.Registry.Actions.TryGet(Phys, out var d) && d.Available;
        bool Checked() => ui.Registry.Actions.TryGet(Phys, out var d) && d.IsChecked != null && d.IsChecked();
        ui.Ops.NewScene();
        yield return Frames(2);

        // ---- no character selected: the row is there, disabled, with its tooltip; ui.action answers unavailable
        ui.Selection.Clear();
        yield return V4OpenViewMenu(c);
        yield return V4Query(c, "menu-item-" + Phys, q);
        string tip = (string)q[0]?["tooltip"];
        c.Check(q[0] != null && (bool?)q[0]["visible"] == true && V4HasClass(q[0], "hs-menu__item--disabled") && !Avail(),
            "PH no selection: the View menu's row «" + L10n.Get(ActionIds.LabelKey(Phys)) + "» is shown and disabled (" + V4Short(q[0]?["classes"]) + ")");
        c.Check(tip != null && tip == L10n.Get("tooltip.view.physics") && tip != "tooltip.view.physics" && tip.IndexOf('\n') < 0, "PH the row's one-line tooltip: " + (tip ?? "none"));
        ui.Shell.Menus.CloseAll();
        var fr = ui.Ops.AddFolder(null, null, -1, UiContext.User());
        ui.Ops.Select(new[] { fr.NewIds[0] });
        yield return Frames(1);
        yield return V4Call(c, new { cmd = "ui.action", action = Phys }, r);
        c.Check(!Avail() && (string)r[0]?["code"] == "unavailable", "PH a folder selected: unavailable (" + V4Short(r[0]) + ")");

        // ---- two characters through the UI path
        var a = new string[1];
        var b = new string[1];
        yield return V4AddFemale(c, a);
        yield return V4AddFemale(c, b);
        if (a[0] == null || b[0] == null) yield break;
        ui.Ops.Select(new[] { a[0] });
        yield return Frames(1);
        yield return V4Motion(c, new { cmd = "chara.motion", key = a[0] }, r);
        c.Check(Avail() && Checked() && (bool?)r[0]?["physics"] == true, "PH one character selected: available, checked, chara.motion physics " + r[0]?["physics"]);

        // ---- the View menu's row, clicked: off; no history entry, the dirty mark kept
        int undo0 = ui.Session.Commands.UndoList.Count;
        bool dirty0 = ui.Session.Commands.IsDirty;
        int toasts0 = ui.Toasts.History.Count;
        yield return V4OpenViewMenu(c);
        string mark = V4Check(c, "tb-view-menu", Phys);
        yield return V4Query(c, "menu-item-" + Phys, q);
        c.Check(mark == "✓" && q[0] != null && !V4HasClass(q[0], "hs-menu__item--disabled"), "PH the row is enabled and checked (mark «" + mark + "»)");
        yield return V4Call(c, new { cmd = "ui.input", events = new object[] { new { type = "pointer", target = "menu-item-" + Phys } }, frames = 2 }, r);
        yield return V4Motion(c, new { cmd = "chara.motion", key = a[0] }, r);
        c.Check((bool?)r[0]?["physics"] == false && !Checked(), "PH a click on the row: chara.motion physics " + r[0]?["physics"] + ", unchecked");
        c.Check(ui.Session.Commands.UndoList.Count == undo0 && ui.Session.Commands.IsDirty == dirty0,
            $"PH no history entry ({ui.Session.Commands.UndoList.Count - undo0}), the dirty mark unchanged ({dirty0} → {ui.Session.Commands.IsDirty})");
        c.Check(ui.Toasts.History.Count == toasts0 + 1 && ui.Toasts.History.Last() == "Info: " + L10n.Format("msg.physicsOff", 1), "PH the toast says what was done: " + ui.Toasts.History.LastOrDefault());
        // ui.action: on again
        yield return V4Call(c, new { cmd = "ui.action", action = Phys }, r);
        bool resOn = (bool?)r[0]?["result"] == true;
        yield return V4Motion(c, new { cmd = "chara.motion", key = a[0] }, r);
        c.Check(resOn && (bool?)r[0]?["physics"] == true && Checked(), "PH ui.action again: on (" + r[0]?["physics"] + ")");

        // ---- the check mark is read live: a change made by chara.motion shows in the next menu
        yield return V4Motion(c, new { cmd = "chara.motion", key = a[0], physics = false }, r);
        yield return V4OpenViewMenu(c);
        string markOff = V4Check(c, "tb-view-menu", Phys);
        ui.Shell.Menus.CloseAll();
        yield return V4Motion(c, new { cmd = "chara.motion", key = a[0], physics = true }, r);
        yield return V4OpenViewMenu(c);
        string markOn = V4Check(c, "tb-view-menu", Phys);
        ui.Shell.Menus.CloseAll();
        c.Check(markOff == "" && markOn == "✓", $"PH the row follows chara.motion: «{markOff}» after physics false, «{markOn}» after true");
        // the viewport's menu has the row
        c.Host.ShowViewportMenu(new Vector2(200, 200));
        yield return Frames(2);
        yield return V4Query(c, "viewport-menu", q);
        var vrow = ui.Shell.Overlay.Q("viewport-menu")?.Q("menu-item-" + Phys);
        c.Check(q[0] != null && vrow != null && !vrow.ClassListContains("hs-menu__item--disabled") && V4Check(c, "viewport-menu", Phys) == "✓", "PH the viewport's menu has the row, enabled and checked");
        ui.Shell.Menus.CloseAll();

        // ---- a mixed selection: all off, then all on
        yield return V4Motion(c, new { cmd = "chara.motion", key = b[0], physics = false }, r);
        ui.Ops.Select(new[] { a[0], b[0] });
        yield return Frames(1);
        bool mixedChecked = Checked();
        yield return V4Call(c, new { cmd = "ui.action", action = Phys }, r);
        yield return V4Motion(c, new { cmd = "chara.motion", key = a[0] }, r);
        bool aOff = (bool?)r[0]?["physics"] == false;
        yield return V4Motion(c, new { cmd = "chara.motion", key = b[0] }, r);
        bool bOff = (bool?)r[0]?["physics"] == false;
        c.Check(mixedChecked && aOff && bOff && !Checked(), $"PH a mixed selection (A on, B off; checked {mixedChecked}): all off (A {aOff}, B {bOff})");
        yield return V4Call(c, new { cmd = "ui.action", action = Phys }, r);
        yield return V4Motion(c, new { cmd = "chara.motion", key = a[0] }, r);
        bool aOn = (bool?)r[0]?["physics"] == true;
        yield return V4Motion(c, new { cmd = "chara.motion", key = b[0] }, r);
        bool bOn = (bool?)r[0]?["physics"] == true;
        c.Check(aOn && bOn && Checked(), $"PH again: all on (A {aOn}, B {bOn})");

        // ---- the positive control: a dynamic-bone tip swings while on and stands bit-equal while off
        ui.Ops.Select(new[] { a[0] });
        yield return V4Call(c, new { cmd = "scene.pause", paused = true }, r);
        yield return V4Motion(c, new { cmd = "chara.motion", key = a[0], look = false, stages = new Dictionary<string, bool> { ["anim"] = false } }, r);
        var ra = ui.Runtime.FindChara(a[0]);
        var dbs = ra?.Motion ? ra.Motion.Get<DynamicBoneStage>() : null;
        var hair = dbs?.Chains.Where(ch => ch.Category == DynamicBoneCategory.Hair && !ch.Foundation && ch.ParticleCount >= 3 && dbs.WantActive(ch)).ToList() ?? new List<DynamicBoneChain>();
        c.Check(hair.Count > 0, "PH the character has active hair chains to watch (Present: " + hair.Count + " of " + (dbs?.Chains.Count ?? 0) + " chains)");
        if (hair.Count == 0) yield break;
        var pushed = new int[1];
        yield return V4Push(c, a[0], pushed);
        c.Check(pushed[0] >= hair.Count, "PH a sideways force on the hair chains (pose.chains.set force [0.01, 0, 0]: " + pushed[0] + " chains)");
        // off, on, off, on: each «on» is measured after the switch turned it on (its first frame left out)
        var off1 = new double[3];
        var on1 = new double[3];
        var off2 = new double[3];
        var on2 = new double[3];
        yield return V4Call(c, new { cmd = "ui.action", action = Phys }, r);
        yield return V4Swing(c, hair, 12, 0, off1);
        yield return V4Call(c, new { cmd = "ui.action", action = Phys }, r);
        yield return V4Swing(c, hair, 12, 1, on1);
        yield return V4Call(c, new { cmd = "ui.action", action = Phys }, r);
        yield return V4Swing(c, hair, 12, 0, off2);
        yield return V4Call(c, new { cmd = "ui.action", action = Phys }, r);
        yield return V4Swing(c, hair, 12, 1, on2);
        c.Check(on1[1] > 1e-4 && on2[1] > 1e-4 && on1[0] < on1[2] && on2[0] < on2[2],
            $"PH the control: with physics on the pushed hair tips move (largest step {on1[1]:0.0000} m, again {on2[1]:0.0000} m; {on1[0]} and {on2[0]} of {on1[2]} frames still); " +
            "each «on» is measured after the switch turned it on, because right after pose.chains.set a paused scene's chain did not move until it was reset (a finding for the lead)");
        c.Check(off1[0] == off1[2] && off2[0] == off2[2] && off1[2] == 12 && off2[2] == 12 && off1[1] == 0 && off2[1] == 0,
            $"PH physics off: the hair tips stay bit-equal over 12 stepped frames, twice ({off1[0]} and {off2[0]} equal, largest step {Math.Max(off1[1], off2[1]):0.000000} m)");

        // ---- the flag's reach over a part under «Hair physics» (stage 810): its bones, measured the same way
        yield return V4Call(c, new { cmd = "hair.use", key = a[0], part = "hair:back" }, r);
        c.Check((bool?)r[0]?["ok"] == true, "PH hair.use of the back hair (" + V4Short(r[0]) + ")");
        var under = dbs.Chains.Where(ch => ch.Category == DynamicBoneCategory.Hair && ch.Foundation && ch.ParticleCount >= 3).ToList();
        c.Check(under.Count > 0, "PH the back hair's chains are under hair physics (Present: " + under.Count + " foundation chains)");
        if (under.Count > 0)
        {
            var hOn = new double[3];
            yield return V4Swing(c, under, 12, 1, hOn);
            yield return V4Call(c, new { cmd = "ui.action", action = Phys }, r);
            var hOff = new double[3];
            yield return V4Swing(c, under, 12, 1, hOff);
            yield return V4Call(c, new { cmd = "ui.action", action = Phys }, r);
            var hOn2 = new double[3];
            yield return V4Swing(c, under, 12, 1, hOn2);
            c.Info($"PH «Hair physics» part (stage 810) under the flag: on: largest step {hOn[1]:0.0000} m ({hOn[0]} of {hOn[2]} frames still); off: largest step {hOff[1]:0.000000} m ({hOff[0]} of {hOff[2]} frames bit-equal after the first); on again: {hOn2[1]:0.0000} m");
            c.Check(hOn[1] > 1e-4 && hOn2[1] > 1e-4 && hOff[0] == hOff[2] && hOff[1] == 0,
                "PH the flag reaches a «Hair physics» part: it swings while on, stands bit-equal from the second moved frame while off, swings again when on");
        }
        yield return V4Call(c, new { cmd = "scene.pause", paused = false }, r);

        // ---- scene.new and scene.load: the state is read live, the loaded character's physics is on
        yield return V4Call(c, new { cmd = "ui.action", action = Phys }, r);   // off before the save
        yield return V4Motion(c, new { cmd = "chara.motion", key = a[0] }, r);
        bool offBeforeSave = (bool?)r[0]?["physics"] == false;
        yield return V4Call(c, new { cmd = "scene.save", name = "v74a_physics", overwrite = true, thumb = "placeholder" }, r);
        c.Check((bool?)r[0]?["ok"] == true && offBeforeSave, "PH saved with the physics off (" + V4Short(r[0]?["name"]) + ")");
        yield return V4Call(c, new { cmd = "scene.new" }, r);
        yield return Frames(2);
        c.Check(!Avail() && !Checked(), "PH after scene.new: unavailable, unchecked");
        yield return V4Call(c, new { cmd = "scene.load", name = "v74a_physics" }, r);
        var loaded = ui.Model.PreOrder().Where(n => n.Kind == NodeKind.Chara).Select(n => n.Id).ToList();
        var okb = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => loaded.Count > 0 && loaded.All(id => ui.Runtime.FindChara(id)?.State == RealizationState.Built), 120, okb);
        ui.Ops.Select(loaded.Take(1));
        yield return Frames(1);
        yield return V4OpenViewMenu(c);
        string markLoaded = V4Check(c, "tb-view-menu", Phys);
        ui.Shell.Menus.CloseAll();
        if (loaded.Count > 0) yield return V4Motion(c, new { cmd = "chara.motion", key = loaded[0] }, r);
        c.Check(okb[0] && loaded.Count == 2 && (bool?)r[0]?["physics"] == true && Checked() && markLoaded == "✓",
            $"PH after scene.load ({loaded.Count} characters built {okb[0]}): physics {r[0]?["physics"]}, the row checked («{markLoaded}»)");
        ui.Ops.NewScene();
        yield return Frames(2);
    }

    // ---------------- MS: the «Messages» panel

    /// <summary>The 7.4 default layout.json (version 2, the sidebar layout), as a file of that build left it.</summary>
    const string V4OldLayout =
        "{\"version\":2,\"regions\":{" +
        "\"left\":{\"size\":360,\"collapsed\":false,\"panels\":[\"workspace\",\"inspector\"],\"active\":\"workspace\"}," +
        "\"right\":{\"size\":380,\"collapsed\":false,\"panels\":[\"add.chara\",\"add.item\",\"add.anime\",\"add.map\",\"add.light\",\"add.pose\",\"scene\",\"history\"],\"active\":\"add.chara\"}," +
        "\"bottom\":{\"size\":300,\"collapsed\":true,\"panels\":[],\"active\":null}},\"hidden\":[]}";

    static IEnumerator V4Messages(Ctx c)
    {
        var ui = c.Ui;
        var q = new JObject[1];
        var r = new JObject[1];
        string Id = MessagesUiModule.PanelId;
        ui.Ops.NewScene();
        yield return Frames(2);

        // ---- nothing registered or built before the panel is asked for; an older layout.json loads unchanged
        int roots0 = ui.Shell.PanelRoots.Count;
        c.Check(!ui.Registry.Panels.TryGet(Id, out _) && !ui.Shell.PanelRoots.ContainsKey(Id) && ui.Shell.RegionOf(Id) == null,
            $"MS at start the panel is neither registered nor built ({roots0} panels built)");
        System.IO.File.WriteAllText(ui.Shell.LayoutFile, V4OldLayout, new System.Text.UTF8Encoding(false));
        ui.Shell.ReloadLayout();
        yield return Frames(2);
        var old = LayoutDocument.Parse(V4OldLayout);
        bool prefix = LayoutRegions.All.All(reg => old.Region(reg).Panels.SequenceEqual(ui.Shell.Layout.Region(reg).Panels.Take(old.Region(reg).Panels.Count)));
        bool absent = ui.Shell.Layout.RegionOf(Id) == null && !ui.Shell.Layout.Hidden.Contains(Id) && !ui.Registry.Panels.TryGet(Id, out _);
        c.Check(prefix && absent && ui.Shell.MigratedFromVersion == -1 && ui.Shell.Layout.Region(LayoutRegions.Bottom).Collapsed == ui.Shell.Regions[LayoutRegions.Bottom].Collapsed,
            "MS the 7.4 layout.json loads as it was: its regions keep their panels in order (" + prefix + "), no «Messages» in it (" + absent + "), no migration");
        c.Check(!ui.Shell.PanelRoots.ContainsKey(Id), "MS still not built after the reload");

        // ---- the headline of each CommandCodes value, in three languages; another code is left as it was
        var heads = new Dictionary<string, string[]>
        {
            ["bad_args"] = new[] { "Invalid input", "入力が正しくありません", "输入无效" },
            ["not_found"] = new[] { "Not found", "見つかりません", "未找到" },
            ["wrong_kind"] = new[] { "Wrong kind of object", "対象の種類が違います", "对象类型不符" },
            ["unsupported"] = new[] { "Not supported", "対応していません", "不支持" },
            ["busy"] = new[] { "Busy, try again later", "処理中のため実行できません", "正忙，请稍后再试" },
            ["internal"] = new[] { "Internal error", "内部エラー", "内部错误" },
        };
        var codes = typeof(HS2Next.Scenes.CommandCodes).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()).OrderBy(x => x, StringComparer.Ordinal).ToList();
        c.Check(codes.SequenceEqual(heads.Keys.OrderBy(x => x, StringComparer.Ordinal)), "MS CommandCodes holds the six codes with a headline: " + string.Join(", ", codes));
        string[] langs = { "en", "ja", "zh-Hans" };
        var bad = new List<string>();
        for (int li = 0; li < langs.Length; li++)
        {
            c.Host.SetLanguage(langs[li], save: false);
            yield return Frames(1);
            string sep = langs[li] == "zh-Hans" ? "：" : ": ";
            foreach (var kv in heads)
            {
                string t = UiContext.FailureText(kv.Key, "engine text");
                if (t != kv.Value[li] + " — " + kv.Key + sep + "engine text") bad.Add(langs[li] + " " + t);
            }
            string other = UiContext.FailureText("io_denied", "engine text");
            if (other != "io_denied" + sep + "engine text") bad.Add(langs[li] + " " + other);
        }
        c.Check(bad.Count == 0, "MS FailureText: «<headline> — <code>: <engine text>» for the six codes in en, ja and zh-Hans; io_denied keeps «io_denied: <engine text>»" + (bad.Count > 0 ? ": " + string.Join(" | ", bad) : ""));
        c.Host.SetLanguage("en", save: false);
        yield return Frames(2);

        // ---- two failures through the UI path, an info toast and a finding about a folder
        int toasts0 = ui.Toasts.History.Count;
        string missing = System.IO.Path.Combine(ui.App.Paths.UserData, "v74a_no_such_card.png");
        yield return V4Call(c, new { cmd = "ui.action", action = ActionIds.AddFemale, args = new { path = missing } }, r);
        string t1 = ui.Toasts.History.LastOrDefault();
        c.Host.SetLanguage("ja", save: false);
        yield return Frames(1);
        yield return V4Call(c, new { cmd = "ui.action", action = ActionIds.AddItem, args = new { @ref = "illusion.hs2#99999999" } }, r);
        string t2 = ui.Toasts.History.LastOrDefault();
        c.Host.SetLanguage("en", save: false);
        yield return Frames(1);
        yield return V4Call(c, new { cmd = "ui.state" }, q);
        var stateToasts = (q[0]?["toasts"] as JArray)?.Select(x => (string)x).ToList() ?? new List<string>();
        c.Check(ui.Toasts.History.Count == toasts0 + 2 && t1 != null && t1.StartsWith("Error: Invalid input — bad_args: ", StringComparison.Ordinal) && stateToasts.Contains(t1),
            "MS a missing card through add.female: the toast «" + t1 + "» (in ui.state)");
        c.Check(t2 != null && t2.StartsWith("Error: 見つかりません — not_found: ", StringComparison.Ordinal) && t2.Contains("99999999") && stateToasts.Contains(t2),
            "MS an item ref not in the list through add.item, in ja: the toast «" + t2 + "»");
        var gone = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => ui.Toasts.Count == 0, 10, gone);
        c.Check(gone[0], "MS the toasts left (" + ui.Toasts.Count + " shown)");
        var fr = ui.Ops.AddFolder(null, null, -1, UiContext.User());
        string folder = fr.NewIds.FirstOrDefault();
        ui.Ops.Select(new[] { folder });
        yield return Frames(1);
        yield return V4Call(c, new { cmd = "ui.action", action = ActionIds.CopyTransform }, r);   // an info toast «Transform copied»
        string longText = "a test finding of package V about this folder, long enough to be cut by the status bar's findings menu at one hundred characters: " + new string('x', 40) + " end";
        ui.Findings.Warning("ui.v74aTest", folder, longText);
        yield return Frames(1);
        var logged = ui.Messages.Entries.Skip(Math.Max(0, ui.Messages.Count - 4)).ToList();
        c.Check(logged.Count == 4 && logged[0].Kind == MessageKind.Error && logged[0].Code == "bad_args" && logged[1].Code == "not_found" && logged[2].Kind == MessageKind.Info
            && logged[3].Kind == MessageKind.Warning && logged[3].NodeId == folder,
            "MS the log's last four: bad_args error, not_found error, info, the folder's warning (" + string.Join(" | ", logged.Select(e => e.Kind + " " + e.Code)) + ")");

        // ---- the panel through the View menu's row
        ui.Selection.Clear();
        yield return V4OpenViewMenu(c);
        yield return V4Query(c, "menu-item-" + ActionIds.MessagesPanel, q);
        c.Check(q[0] != null && (bool?)q[0]["visible"] == true && !V4HasClass(q[0], "hs-menu__item--disabled"), "MS the View menu has the row «" + L10n.Get(ActionIds.LabelKey(ActionIds.MessagesPanel)) + "»");
        int roots1 = ui.Shell.PanelRoots.Count;
        yield return V4Call(c, new { cmd = "ui.input", events = new object[] { new { type = "pointer", target = "menu-item-" + ActionIds.MessagesPanel } }, frames = 3 }, r);
        yield return Frames(2);
        var mp = ui.Shell.PanelRoots.TryGetValue(Id, out var root) ? root.Q<MessagesPanel>() : null;
        c.Check(mp != null && MessagesUiModule.PanelShown(ui) && ui.Shell.RegionOf(Id) == LayoutRegions.Bottom && ui.Shell.PanelRoots.Count == roots1 + 1,
            $"MS the row opens the panel in the bottom region, built now ({roots1} → {ui.Shell.PanelRoots.Count} panels built)");
        if (mp == null) yield break;
        mp.Fill();
        yield return Frames(2);
        yield return V4Call(c, new { cmd = "ui.query", name = ".hs-messages__row", all = true }, q);
        int rows = (int?)q[0]?["count"] ?? -1;
        c.Check(rows == ui.Messages.Count && rows >= 4, $"MS one row per message ({rows} rows, {ui.Messages.Count} in the log)");
        // newest first: 0 = the folder's finding, 1 = the info toast, 2 = not_found, 3 = bad_args
        var want = new (string kind, string text)[] { ("Warning", "ui.v74aTest: " + longText), ("Info", L10n.Get("msg.transformCopied")), ("Error", t2.Substring("Error: ".Length)), ("Error", t1.Substring("Error: ".Length)) };
        for (int i = 0; i < want.Length; i++)
        {
            yield return V4Query(c, "messages-row-" + i + "-kind", q);
            string kind = (string)q[0]?["text"];
            yield return V4Query(c, "messages-row-" + i + "-text", q);
            string text = (string)q[0]?["text"];
            c.Check(kind == want[i].kind && text == want[i].text, $"MS row {i}: «{kind}» «{text}»");
        }
        yield return V4Query(c, "messages-row-0-node", q);
        string nodeText = (string)q[0]?["text"];
        c.Check(nodeText == ui.Model.Find(folder)?.Label && (bool?)q[0]?["enabled"] == true, "MS the finding's row links its node «" + nodeText + "»; the uncut text has " + longText.Length + " characters");
        yield return V4Query(c, "messages-row-2-node", q);
        c.Check(q[0] == null, "MS a toast's row has no node link");
        yield return V4Call(c, new { cmd = "ui.input", events = new object[] { new { type = "pointer", target = "messages-row-0-node" } }, frames = 2 }, r);
        c.Check(ui.Selection.Count == 1 && ui.Selection.Primary == folder, "MS a click on the link selects the folder (" + ui.Selection.Primary + ")");

        // ---- «Copy» and «Copy all»: what the panel hands to the clipboard (the machine's clipboard is not touched by the test)
        var copied = new List<string>();
        var writer0 = MessagesPanel.ClipboardWriter;
        MessagesPanel.ClipboardWriter = t => copied.Add(t);
        try
        {
            // the info row (row 1, short) is clicked where it is seen (the 640x480 batch screen leaves a low bottom region)
            var row1 = mp.Q("messages-row-1");
            if (row1 != null) mp.Q<ScrollView>("messages-list")?.ScrollTo(row1);
            yield return Frames(2);
            yield return V4Call(c, new { cmd = "ui.input", events = new object[] { new { type = "pointer", target = "messages-row-1-text" } }, frames = 2 }, r);
            yield return V4Call(c, new { cmd = "ui.input", events = new object[] { new { type = "pointer", target = "messages-copy" } }, frames = 2 }, r);
            string got = copied.LastOrDefault();
            var e1 = mp.Shown.Count > 1 ? mp.Shown[1] : null;
            c.Check(copied.Count == 1 && e1 != null && mp.Selected == e1 && got == mp.LineOf(e1) && got.EndsWith("  Info  " + L10n.Get("msg.transformCopied"), StringComparison.Ordinal),
                "MS a click selects the row and «Copy» hands its line to the clipboard: «" + got + "»");
            yield return V4Call(c, new { cmd = "ui.input", events = new object[] { new { type = "pointer", target = "messages-copyall" } }, frames = 2 }, r);
            string all = copied.Count == 2 ? copied[1] : "";
            string expect = string.Concat(mp.Shown.Reverse().Select(e => mp.LineOf(e) + "\n"));
            c.Check(all == expect && all.EndsWith(mp.LineOf(mp.Shown[0]) + "\n", StringComparison.Ordinal) && all.Contains(longText),
                $"MS «Copy all»: the {mp.Shown.Count} rows' lines, oldest first, the finding uncut ({all.Length} characters)");
        }
        finally { MessagesPanel.ClipboardWriter = writer0; }
        yield return V4Query(c, "messages-status", q);
        c.Check(((string)q[0]?["text"] ?? "") == L10n.Format("messages.copied", mp.Shown.Count), "MS the status says what was copied: " + (string)q[0]?["text"]);

        // ---- the filter hides the info rows
        int infos = ui.Messages.Entries.Count(e => e.Kind == MessageKind.Info);
        var filter = mp.Q<DropdownField>("messages-filter");
        filter.value = MessagesPanel.FilterWarning;
        yield return Frames(2);
        yield return V4Call(c, new { cmd = "ui.query", name = ".hs-messages__row", all = true }, q);
        int rowsW = (int?)q[0]?["count"] ?? -1;
        yield return V4Call(c, new { cmd = "ui.query", name = ".hs-messages__row--info", all = true }, q);
        int infoRows = (int?)q[0]?["count"] ?? -1;
        c.Check(infos > 0 && infoRows == 0 && rowsW == ui.Messages.Count - infos, $"MS the filter «{L10n.Get("messages.filter.warning")}» hides the {infos} info rows ({rowsW} rows shown)");
        filter.value = MessagesPanel.FilterAll;
        yield return Frames(2);

        // ---- «Clear»: the log empties, the session's findings stay; a later failure shows again
        int findings0 = ui.Findings.Count;
        yield return V4Call(c, new { cmd = "ui.input", events = new object[] { new { type = "pointer", target = "messages-clear" } }, frames = 2 }, r);
        yield return V4Call(c, new { cmd = "ui.query", name = ".hs-messages__row", all = true }, q);
        int rowsC = (int?)q[0]?["count"] ?? -1;
        yield return V4Query(c, "messages-empty", q);
        c.Check(ui.Messages.Count == 0 && rowsC == 0 && (bool?)q[0]?["visible"] == true && ui.Findings.Count == findings0,
            $"MS «Clear» empties the panel ({rowsC} rows, «{(string)q[0]?["text"]}»); the session keeps its {ui.Findings.Count} findings");
        yield return V4Call(c, new { cmd = "ui.action", action = ActionIds.AddItem, args = new { @ref = "illusion.hs2#99999998" } }, r);
        yield return Frames(2);
        yield return V4Query(c, "messages-row-0-text", q);
        c.Check(ui.Messages.Count == 1 && ((string)q[0]?["text"] ?? "").StartsWith("Not found — not_found: ", StringComparison.Ordinal), "MS a later failure shows at once: " + (string)q[0]?["text"]);

        // ---- the findings menu's last entry opens the panel; the layout keeps it; «Reset layout» keeps it in the bottom region, collapsed
        ui.Shell.SetCollapsed(ui.Shell.Regions[LayoutRegions.Bottom], true, true);
        yield return Frames(2);
        Ev(c, new { type = "pointer", target = "status-finding", phase = "down" });
        yield return Frames(2);
        yield return V4Query(c, "menu-item-messages", q);
        var lastRow = ui.Shell.Overlay.Q("findings-menu")?.Children().LastOrDefault();
        c.Check(q[0] != null && (bool?)q[0]["visible"] == true && lastRow != null && lastRow.name == "menu-item-messages",
            "MS the findings menu's last entry is «" + L10n.Get("status.allMessages") + "»");
        yield return V4Call(c, new { cmd = "ui.input", events = new object[] { new { type = "pointer", target = "menu-item-messages" } }, frames = 2 }, r);
        c.Check(MessagesUiModule.PanelShown(ui), "MS it opens the panel");
        ui.Shell.SaveLayout();
        var saved = LayoutDocument.Parse(System.IO.File.ReadAllText(ui.Shell.LayoutFile));
        c.Check(saved?.RegionOf(Id) == LayoutRegions.Bottom, "MS layout.json lists the panel in the bottom region once it was opened");
        yield return V4Call(c, new { cmd = "ui.action", action = ActionIds.UiResetLayout }, r);
        yield return Frames(2);
        var bottom = ui.Shell.Regions[LayoutRegions.Bottom];
        c.Check(ui.Shell.RegionOf(Id) == LayoutRegions.Bottom && bottom.Collapsed, $"MS «Reset layout»: the panel in the bottom region, the region collapsed ({bottom.Collapsed}; bottom: {string.Join(", ", bottom.Panels)})");

        // ---- at most 200 kept
        ui.Messages.Clear();
        for (int i = 0; i < 210; i++) ui.Toasts.Show("v74a cap " + i, HS2Next.UI.Widgets.ToastKind.Info, 0.5f);
        yield return Frames(1);
        double chars = ui.Messages.Entries.Sum(e => (double)(e.Text?.Length ?? 0)) / Math.Max(1, ui.Messages.Count);
        c.Check(ui.Toasts.History.Count == HS2Next.UI.Widgets.Toasts.HistoryLimit && ui.Messages.Count == MessageLog.Capacity && ui.Messages.Entries.Last().Text == "v74a cap 209",
            $"MS the toast history keeps {ui.Toasts.History.Count} and the log {ui.Messages.Count} entries (the newest last)");
        c.Info($"MS one log entry: an object of 7 fields (about 100 B) and its text (2 B per character; {chars:0} characters on average here); 200 entries of 200 characters are about 100 KB");
        ui.Messages.Clear();
        ui.Ops.NewScene();
        yield return Frames(2);
    }
}
