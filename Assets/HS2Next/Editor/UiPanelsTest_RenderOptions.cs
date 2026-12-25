// UiPanelsTest.play group RO (Phase 7.4a package U, U3): the app's render settings in File ▸ Options (OptionDefs.RenderFileKeys:
// anti-aliasing, TAA quality, grading, ambient, light falloff, shadow distance, screen-space reflections).
//   RO1  the dialog has a row per key, in the Rendering section, the TAA labels marked experimental, no note pointing at app.options
//   RO2  nothing set: every option follows the settings file (no value in options.json), the values in use (app.options) are
//        the settings file's (RenderOptionsModule.SettingsFileValues) and every row shows its value (read with ui.query)
//   RO3  each option set through the dialog with ui.input (a drop-down's menu item, the slider's typed field, the switch): the
//        option's value in options.json, app.options and the row show it, and it differs from the settings file (positive
//        control of RO2); the renderer follows without a restart: the view camera's anti-aliasing mode (FXAA), the
//        reflections' state (SsrControl: the option on)
//   RO4  a start after the change: the settings file's values applied again, then the options as the UI start applies them:
//        the values set win; options.json (read back) holds them
//   RO5  the command line wins and locks the row (-uiOption, as OptionLayers sees it): the row disabled, its tooltip says so
//   RO6  ↺ on every row: the option leaves options.json, every value in use is the settings file's again, the renderer back
// Run alone: & Tools\unity_batch.ps1 -Method UiPanelsTest.Run -NoQuit -MethodArgs @('-only','RO')
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2Next;
using HS2Next.UI.Bridge;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

public static partial class UiPanelsTest
{
    [UnityEditor.InitializeOnLoadMethod]
    static void RegisterRenderOptionsGroup()
    {
        if (!Groups.Any(g => g.id == "RO")) Groups.Add(("RO", RenderOptionsGroup));
    }

    static string RoName(string key) => key.Substring(key.IndexOf('.') + 1);

    /// <summary>A bridge command run to its end (the reply, or null).</summary>
    static IEnumerator RoCall(Ctx c, object request, JObject[] into)
    {
        into[0] = null;
        var t = c.App.Bridge.Execute(Newtonsoft.Json.JsonConvert.SerializeObject(request));
        var ok = new bool[1];
        yield return WaitFor(() => t.IsCompleted, 30, ok);
        if (t.IsCompleted && !t.IsFaulted) try { into[0] = JObject.Parse(t.Result); } catch (Exception) { }
    }

    static void RoEv(Ctx c, object o) => UiCommands.Send(c.Host, JObject.FromObject(o), out _);
    static void RoClick(Ctx c, VisualElement e) { var p = e.worldBound.center; RoEv(c, new { type = "pointer", phase = "click", x = p.x, y = p.y, button = 0 }); }

    /// <summary>A value as compared here: strings as they are, numbers rounded to 0.001, switches as RenderOptions' on / off.</summary>
    static string RoText(JToken t)
    {
        if (t == null) return "<none>";
        if (t.Type == JTokenType.Boolean) return (bool)t ? "on" : "off";
        if (t.Type == JTokenType.Float || t.Type == JTokenType.Integer) return Math.Round((double)t, 3).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return (string)t;
    }

    static AntialiasingMode? RoCameraAa(Ctx c)
    {
        var cam = c.Ui.Viewport?.ViewCamera;
        return cam && cam.TryGetComponent(out UniversalAdditionalCameraData d) ? d.antialiasing : (AntialiasingMode?)null;
    }

    static IEnumerator RenderOptionsGroup(Ctx c)
    {
        var ui = c.Ui;
        var keys = OptionDefs.RenderFileKeys;
        var file = RenderOptionsModule.SettingsFileValues;
        c.Check(file != null && keys.Count == 7 && keys.All(k => file[RoName(k)] != null), "RO0 the settings file's render values taken at the UI start (" + file?.ToString(Newtonsoft.Json.Formatting.None) + ")");
        if (file == null) yield break;
        // the values as the settings file's render block gives them to RenderOptions.Apply (ToJson's taaExperimental is a reply
        // member, not a setting)
        var fileBlock = (JObject)file.DeepClone();
        fileBlock.Remove("taaExperimental");
        var reply = new JObject[1];
        ui.Registry.Run(ActionIds.FileOptions, "test");
        yield return PlayModeHarness.WaitFrames(3);
        var op = OptionsPanel.Open;
        c.Check(op != null, "the options dialog");
        if (op == null) yield break;
        try
        {
            // ---------------------------------------------------------------- RO1
            var section = op.Q("options-section-rendering");
            var rows = keys.Select(k => op.Q("option-" + k)).ToList();
            string aaTaa = L10n.Get(OptionDefs.Get(OptionDefs.RenderAa).ChoiceLabelKey("taa")), tq = L10n.Get(OptionDefs.Get(OptionDefs.RenderTaaQuality).LabelKey);
            bool note = section != null && section.Query<Label>().ToList().Any(l => l.text == L10n.Get("options.renderingNote36"));
            c.Check(rows.All(r => r != null && section != null && section.Contains(r)) && op.Controls[OptionDefs.RenderAa] is DropdownField && op.Controls[OptionDefs.RenderShadowDistance] is Slider && op.Controls[OptionDefs.RenderSsr] is Toggle,
                "RO1 a row per render setting in the Rendering section (drop-downs, the distance slider, the reflections switch)");
            c.Check(L10n.Language == "en" && aaTaa.Contains("experimental") && tq.Contains("experimental") && !note,
                "RO1 TAA marked experimental (\"" + aaTaa + "\", \"" + tq + "\"); no note pointing at app.options");

            // ---------------------------------------------------------------- RO2
            yield return RoCall(c, new { cmd = "app.options" }, reply);
            var render0 = reply[0]?["render"] as JObject;
            var bad = new List<string>();
            foreach (var k in keys)
            {
                ui.Options.Get(k, out string src);
                yield return RoCall(c, new { cmd = "ui.query", name = "option-control-" + k }, reply);
                string shown = RoText((reply[0]?["elements"] as JArray)?.FirstOrDefault()?["value"]);
                string want = RoText(file[RoName(k)]);
                if (src != "default" || RoText(render0?[RoName(k)]) != want || shown != want) bad.Add(k + ": " + src + ", in use " + RoText(render0?[RoName(k)]) + ", shown " + shown + ", file " + want);
            }
            c.Check(bad.Count == 0 && render0 != null, "RO2 nothing set: every option follows the settings file, app.options and the rows show its values" + (bad.Count > 0 ? " (" + string.Join("; ", bad) + ")" : ""));

            // ---------------------------------------------------------------- RO3: each option set through the dialog
            var aaBefore = RoCameraAa(c);
            bool ssrBefore = SsrControl.Last.Option;
            var set = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var k in keys)
            {
                var d = OptionDefs.Get(k);
                string inUse = RoText(file[RoName(k)]);
                op.Reveal(k);
                yield return PlayModeHarness.WaitFrames(4);
                var control = op.Controls[k];
                string target = null;
                if (control is DropdownField dd)
                {
                    target = d.Choices.First(ch => ch != inUse);
                    RoClick(c, dd.Q(className: "unity-base-popup-field__input") ?? dd);
                    yield return PlayModeHarness.WaitFrames(3);
                    string label = L10n.Get(d.ChoiceLabelKey(target));
                    var item = dd.panel.visualTree.Query(className: "unity-base-dropdown__item").ToList().FirstOrDefault(i => i.Q<Label>()?.text == label);
                    if (item != null) RoClick(c, item);
                    else c.Info("RO3 " + k + ": no menu item \"" + label + "\"");
                    dd.panel.visualTree.Q(className: "unity-base-dropdown")?.RemoveFromHierarchy();
                }
                else if (control is Slider sl)
                {
                    double to = Math.Abs(double.Parse(inUse, System.Globalization.CultureInfo.InvariantCulture) - 250) < 1 ? 150 : 250;
                    target = RoText(new JValue(to));
                    var field = (VisualElement)sl.Q<TextField>() ?? sl.Q(className: "unity-base-slider__text-field");
                    if (field != null)
                    {
                        RoClick(c, field);
                        yield return PlayModeHarness.WaitFrames(2);
                        RoEv(c, new { type = "key", key = "A", mods = new[] { "ctrl" } });
                        RoEv(c, new { type = "key", key = "Delete" });
                        RoEv(c, new { type = "text", text = target });
                        RoEv(c, new { type = "key", key = "Return" });
                        yield return PlayModeHarness.WaitFrames(2);
                        (op.panel?.focusController?.focusedElement as VisualElement)?.Blur();
                    }
                    else c.Info("RO3 " + k + ": the slider has no typed field");
                }
                else if (control is Toggle tg)
                {
                    target = inUse == "on" ? "off" : "on";
                    RoClick(c, tg.Q(className: "unity-toggle__input") ?? tg);
                }
                yield return PlayModeHarness.WaitFrames(4);
                set[k] = target;
                var v = ui.Options.Get(k, out string src);
                yield return RoCall(c, new { cmd = "app.options" }, reply);
                string inUseNow = RoText(reply[0]?["render"]?[RoName(k)]);
                yield return RoCall(c, new { cmd = "ui.query", name = "option-control-" + k }, reply);
                string shown = RoText((reply[0]?["elements"] as JArray)?.FirstOrDefault()?["value"]);
                c.Check(src == "file" && RoText(JToken.FromObject(v)) == target && inUseNow == target && shown == target && target != inUse,
                    "RO3 " + k + " set through the dialog to " + target + ": the option (" + src + " " + RoText(JToken.FromObject(v)) + "), app.options (" + inUseNow + ") and the row (" + shown + ") show it; the settings file says " + inUse);
            }
            yield return PlayModeHarness.WaitFrames(6);
            var aaAfter = RoCameraAa(c);
            var wantAa = set[OptionDefs.RenderAa] == "fxaa" ? AntialiasingMode.FastApproximateAntialiasing : set[OptionDefs.RenderAa] == "smaa" ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                : set[OptionDefs.RenderAa] == "taa" ? AntialiasingMode.TemporalAntiAliasing : AntialiasingMode.None;
            c.Check(aaAfter == wantAa && aaBefore != wantAa, "RO3 the view camera's anti-aliasing follows at once: " + aaBefore + " → " + aaAfter + " (" + set[OptionDefs.RenderAa] + ")");
            c.Check(SsrControl.Last.Option == (set[OptionDefs.RenderSsr] == "on") && ssrBefore != SsrControl.Last.Option,
                "RO3 the reflections follow at once: SsrControl's option " + ssrBefore + " → " + SsrControl.Last.Option + " (reason " + (SsrControl.Last.Reason ?? "none, drawn") + ")");

            // ---------------------------------------------------------------- RO4: a start after the change
            ui.Options.Save();
            RenderOptions.Apply((JObject)fileBlock.DeepClone(), "test");   // the settings file read again, as at a start
            bool fileBack = keys.All(k => RoText(RenderOptions.ToJson()[RoName(k)]) == RoText(file[RoName(k)]));
            RenderOptionsModule.ApplyRenderOptions(ui);                // then the options, as the UI start applies them
            var now = RenderOptions.ToJson();
            var stored = OptionsDocument.Parse(File.ReadAllText(ui.Options.FilePath));
            var miss = keys.Where(k => RoText(now[RoName(k)]) != set[k] || stored == null || !stored.Has(k) || RoText(JToken.FromObject(stored.Get(k))) != set[k]).ToList();
            c.Check(fileBack && miss.Count == 0, "RO4 a start: the settings file's values first, then the options set here win; options.json holds them" + (miss.Count > 0 ? " (" + string.Join(", ", miss) + ")" : ""));

            // ---------------------------------------------------------------- RO5: the command line wins and locks the row
            ui.Options.Layers.CommandLine[OptionDefs.RenderAa] = "none";
            RenderOptionsModule.ApplyRenderOptions(ui);
            ui.Dialogs.Press("close");
            yield return PlayModeHarness.WaitFrames(2);
            ui.Registry.Run(ActionIds.FileOptions, "test");
            yield return PlayModeHarness.WaitFrames(3);
            op = OptionsPanel.Open;
            var lockedRow = op?.Q("option-" + OptionDefs.RenderAa);
            c.Check(op != null && RenderOptions.Aa == "none" && op.Controls[OptionDefs.RenderAa].enabledSelf == false && (lockedRow?.tooltip ?? "").Contains(L10n.Get("options.lockedByCommandLine")),
                "RO5 a command-line value wins (" + RenderOptions.Aa + ") and locks the row (tooltip \"" + lockedRow?.tooltip + "\")");
            ui.Options.Layers.CommandLine.Remove(OptionDefs.RenderAa);
            RenderOptionsModule.ApplyRenderOptions(ui);
            if (op == null) yield break;
            ui.Dialogs.Press("close");
            yield return PlayModeHarness.WaitFrames(2);
            ui.Registry.Run(ActionIds.FileOptions, "test");
            yield return PlayModeHarness.WaitFrames(3);
            op = OptionsPanel.Open;
            if (op == null) yield break;

            // ---------------------------------------------------------------- RO6: ↺ on every row
            foreach (var k in keys)
            {
                op.Reveal(k);
                yield return PlayModeHarness.WaitFrames(3);
                var reset = op.Q<Button>("option-reset-" + k);
                if (reset != null) RoClick(c, reset);
                yield return PlayModeHarness.WaitFrames(2);
            }
            yield return PlayModeHarness.WaitFrames(4);
            ui.Options.Save();
            var after = RenderOptions.ToJson();
            var stored2 = OptionsDocument.Parse(File.ReadAllText(ui.Options.FilePath));
            var left = keys.Where(k => { ui.Options.Get(k, out string s); return s != "default" || RoText(after[RoName(k)]) != RoText(file[RoName(k)]) || stored2 == null || stored2.Has(k); }).ToList();
            c.Check(left.Count == 0, "RO6 ↺ on every row: the options leave options.json and the settings file's values are in use again" + (left.Count > 0 ? " (" + string.Join(", ", left) + ")" : ""));
            yield return PlayModeHarness.WaitFrames(6);
            c.Check(RoCameraAa(c) == aaBefore && SsrControl.Last.Option == ssrBefore, "RO6 the renderer back: anti-aliasing " + RoCameraAa(c) + ", the reflections' option " + SsrControl.Last.Option);
        }
        finally
        {
            ui.Options.Layers.CommandLine.Remove(OptionDefs.RenderAa);
            foreach (var k in keys) if (ui.Options.Layers.File.Has(k)) ui.Options.Set(k, null);
            RenderOptions.Apply((JObject)fileBlock.DeepClone(), "test");
            RenderOptionsModule.ApplyRenderOptions(ui);
            c.Host.Root?.panel?.visualTree?.Q(className: "unity-base-dropdown")?.RemoveFromHierarchy();
            if (ui.Dialogs.IsModalOpen) ui.Dialogs.Press("close");
        }
    }
}
