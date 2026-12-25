// UiPanelsTest.hc1 (Phase 7.4a package C): the owner's hand check 1 of the code review of 2026-11-14 turned into a row, an Editor
// play session of its own with the UI (-nographics works: no pixel is read). The session's data root is a sandbox folder under
// Spike/out/ui_options_copy (the launch override's dataRoot): its settings file, UserData and the destination of the move all lie
// there, so neither the project's settings file nor a user folder is written (the sandbox settings name the HS2 folder, the mod
// folders and the cache of this machine's settings, read at the start). Driven through ui.action and ui.input; judged by the
// toasts, the sandbox settings file and the files:
//   HC1  Options › Folders › UserData «Change…»: the folder picker inline, a destination typed and confirmed, «copy my files there»
//        on, OK - and the Options dialog closed in the same frame, before the copy is polled once: afterwards the result toast
//        appears, `userData` in the settings file names the destination, and the seeded work files are there (review fix P066#2 /
//        X08#1: the copy was polled on the Options panel's scheduler, which stops once the panel is detached: no toast, no
//        `userData`).
// Run: & Tools\unity_batch.ps1 -Method UiPanelsTest.RunOptionsCopy -NoQuit -NoGraphics
// Report: Spike/out/ui/ui_options_copy_report.txt ("SUMMARY: N PASS, M FAIL").
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.App;
using HS2Next.Content;
using HS2Next.UI;
using HS2Next.UI.Bridge;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiPanelsTest
{
    public const int OptionsCopyPort = 18107;
    static string OcSandbox => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "ui_options_copy");
    static string OcRoot => Path.Combine(OcSandbox, "root");
    static string OcDest => Path.Combine(OcSandbox, "moved_userdata");
    static string OcReport => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "ui", "ui_options_copy_report.txt");
    static readonly string[] OcSeeds = { "scene/hc1_probe_1.hs2nscene", "scene/hc1_probe_2.hs2nscene", "chara/hc1_probe.hs2nchara" };

    /// <summary>-executeMethod entry (Tools/unity_batch.ps1 -NoQuit): a fresh sandbox data root, then the play session.</summary>
    public static void RunOptionsCopy()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OcReport));
        File.WriteAllText(OcReport, "SUMMARY: 0 PASS, 1 FAIL (the play session did not finish)\n", new UTF8Encoding(false));
        // the sandbox is the test's own folder of plain files and folders: no link is made in it (checked before the delete)
        if (Directory.Exists(OcSandbox))
        {
            var links = new DirectoryInfo(OcSandbox).EnumerateFileSystemInfos("*", SearchOption.AllDirectories).Where(i => (i.Attributes & FileAttributes.ReparsePoint) != 0).ToList();
            if (links.Count > 0) { File.WriteAllText(OcReport, "SUMMARY: 0 PASS, 1 FAIL (the sandbox holds a link; not deleted: " + links[0].FullName + ")\n"); UnityEditor.EditorApplication.Exit(1); return; }
            Directory.Delete(OcSandbox, true);
        }
        var dev = ContentSettings.LoadDefault();
        Directory.CreateDirectory(Path.Combine(OcRoot, "Config"));
        var settings = new JObject { ["hs2Root"] = dev.hs2Root ?? "", ["modsFolders"] = new JArray(dev.modsFolders ?? Array.Empty<string>()), ["cacheDir"] = dev.ResolvedCacheDir };
        File.WriteAllText(Path.Combine(OcRoot, "Config", "settings.local.json"), settings.ToString(Formatting.Indented), new UTF8Encoding(false));
        foreach (var s in OcSeeds)
        {
            string f = Path.Combine(OcRoot, "UserData", s.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllBytes(f, Enumerable.Range(0, 4096).Select(i => (byte)(i * 7)).ToArray());
        }
        Directory.CreateDirectory(OcDest);
        string launch = "{\"app\":{\"autoStart\":true},\"ui\":{\"enabled\":true,\"language\":\"en\"},\"bridge\":{\"port\":" + OptionsCopyPort +
            ",\"allowQuit\":false},\"dataRoot\":" + JsonConvert.ToString(OcRoot) + "}";
        PlayModeHarness.Start("UiPanelsTest.OptionsCopyPlay", OcReport, 10, true, launch);
    }

    static bool OcUnder(string path, string dir)
    {
        if (string.IsNullOrEmpty(path)) return false;
        string p = Path.GetFullPath(path).TrimEnd('\\', '/') + Path.DirectorySeparatorChar, d = Path.GetFullPath(dir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        return p.StartsWith(d, StringComparison.OrdinalIgnoreCase);
    }

    static bool OcInViewport(VisualElement e, Vector2 p)
    {
        for (var x = e?.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is ScrollView sv && !sv.contentViewport.worldBound.Contains(p)) return false;
        return e != null;
    }

    /// <summary>A click through the panel at an element's centre (scrolled into its scroll views first); false when the point does
    /// not reach the element.</summary>
    static IEnumerator OcClick(Ctx c, VisualElement e, bool[] hit)
    {
        hit[0] = false;
        if (e == null) yield break;
        for (var x = e.hierarchy.parent; x != null; x = x.hierarchy.parent) if (x is ScrollView sv) sv.ScrollTo(e);
        yield return PlayModeHarness.WaitFrames(3);
        Vector2 p = e.worldBound.center;
        var picked = c.Host.Root.panel.Pick(p) as VisualElement;
        bool on = false;
        for (var x = picked; x != null; x = x.hierarchy.parent) if (x == e) { on = true; break; }
        if (!on || !OcInViewport(e, p)) { c.Info("HC1: the point " + p + " reaches " + (picked?.name ?? "none") + ", not " + e.name); yield break; }
        UiCommands.Send(c.Host, JObject.FromObject(new { type = "pointer", x = p.x, y = p.y, button = 0 }), out _);
        yield return PlayModeHarness.WaitFrames(2);
        hit[0] = true;
    }

    static IEnumerator OptionsCopyPlay()
    {
        var c = new Ctx();
        c.Rep.AppendLine($"UiPanelsTest.hc1 (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}, screen {Screen.width}x{Screen.height}, sandbox {OcSandbox})");
        var ok = new bool[1];
        var sw = System.Diagnostics.Stopwatch.StartNew();
        yield return PlayModeHarness.WaitUntil(() => AppCore.Current != null && AppCore.Current.Stage != AppStage.Starting, 240, ok);
        c.App = AppCore.Current;
        c.Group = "H";
        c.Check(ok[0] && c.App.Stage == AppStage.Ready, "app ready (" + (c.App?.Stage.ToString() ?? "none") + (c.App?.Error != null ? ": " + c.App.Error : "") + ")");
        yield return PlayModeHarness.WaitUntil(() => UiHost.Current != null && UiHost.Current.IsReady, 60, ok);
        c.Host = UiHost.Current;
        c.Check(ok[0], "UiHost ready");
        string file = c.App?.Paths?.SettingsFile, source = c.App?.Paths?.UserData;
        // nothing is written unless the settings file and UserData are the sandbox's
        bool sandboxed = OcUnder(file, OcRoot) && OcUnder(source, OcRoot);
        c.Check(sandboxed, "the settings file and UserData are the sandbox's (" + file + ", " + source + ")");
        if (ok[0] && sandboxed)
        {
            c.Group = "HC1";
            var body = OptionsCopy(c, file, source);
            while (true)
            {
                bool more;
                try { more = body.MoveNext(); }
                catch (Exception ex) { c.Check(false, "threw " + ex); break; }
                if (!more) break;
                yield return body.Current;
            }
            while (c.Ui.Dialogs != null && c.Ui.Dialogs.IsModalOpen) c.Ui.Dialogs.CloseCurrent();
        }
        c.Rep.Insert(0, $"SUMMARY: {c.Pass} PASS, {c.Fail} FAIL, {c.Warn} WARN ({sw.Elapsed.TotalSeconds:F0} s)\n");
        File.WriteAllText(OcReport, c.Rep.ToString(), new UTF8Encoding(false));
        Debug.Log($"UI OPTIONS COPY TEST DONE: {c.Pass} PASS, {c.Fail} FAIL");
        PlayModeHarness.ExitCode = c.Fail > 0 ? 1 : 0;
    }

    static IEnumerator OptionsCopy(Ctx c, string file, string source)
    {
        var ui = c.Ui;
        var hit = new bool[1];
        c.Check(OcSeeds.All(s => File.Exists(Path.Combine(source, s.Replace('/', Path.DirectorySeparatorChar)))) && Directory.Exists(OcDest) && !Directory.EnumerateFileSystemEntries(OcDest).Any(),
            "the seeded work files are in UserData, the destination folder is empty");
        yield return HcCall(c, new { cmd = "ui.action", action = ActionIds.FileOptions });
        yield return PlayModeHarness.WaitFrames(4);
        var p = OptionsPanel.Open;
        if (!HcCheck(c, HcOk && p != null && ui.Dialogs.IsModalOpen, "ui.action file.options opens the Options dialog (" + HcShort + ")")) yield break;
        yield return OcClick(c, p.Q<Button>("setting-change-userData"), hit);
        if (!HcCheck(c, hit[0], "a click on UserData «Change…»")) yield break;
        var path = p.Q<TextField>("folderpicker.path");
        if (!HcCheck(c, path != null, "the folder picker opens inline")) yield break;
        yield return OcClick(c, path.Q(className: TextField.inputUssClassName) ?? path, hit);
        UiCommands.Send(c.Host, JObject.FromObject(new { type = "key", key = "A", mods = new[] { "ctrl" } }), out _);
        UiCommands.Send(c.Host, JObject.FromObject(new { type = "text", text = OcDest }), out _);
        UiCommands.Send(c.Host, JObject.FromObject(new { type = "key", key = "Return" }), out _);
        yield return PlayModeHarness.WaitFrames(3);
        yield return OcClick(c, p.Q<Button>("folderpicker.select"), hit);
        if (!HcCheck(c, hit[0], "the destination typed into the picker and «Select» pressed")) yield break;
        yield return PlayModeHarness.WaitFrames(3);
        var copy = p.Q<Toggle>("settings-userData-copy");
        var okButton = p.Q<Button>("settings-userData-ok");
        var message = p.Q<Label>("settings-userData-message");
        if (!HcCheck(c, copy != null && copy.value && okButton != null && message != null && message.text.Contains(OcDest),
            "the move box names the destination, «copy my files there» is on (" + message?.text + ")")) yield break;
        int toasts0 = ui.Toasts.History.Count;
        string ud0 = (string)SettingsJson(file)?["userData"];
        // OK, then at once (the same frame) Esc: the Options dialog is gone before the copy is polled the first time
        for (var x = okButton.hierarchy.parent; x != null; x = x.hierarchy.parent) if (x is ScrollView sv) sv.ScrollTo(okButton);
        yield return PlayModeHarness.WaitFrames(3);
        Vector2 at = okButton.worldBound.center;
        var picked = c.Host.Root.panel.Pick(at) as VisualElement;
        bool onOk = false;
        for (var x = picked; x != null; x = x.hierarchy.parent) if (x == okButton) { onOk = true; break; }
        if (!HcCheck(c, onOk && OcInViewport(okButton, at), "OK is under the pointer (" + (picked?.name ?? "none") + ")")) yield break;
        int frame0 = Time.frameCount;
        UiCommands.Send(c.Host, JObject.FromObject(new { type = "pointer", x = at.x, y = at.y, button = 0 }), out _);
        bool started = ui.Toasts.History.Skip(toasts0).Any(h => h.StartsWith("Info:", StringComparison.Ordinal));
        UiCommands.Send(c.Host, JObject.FromObject(new { type = "key", key = "Escape" }), out _);
        bool closed = !ui.Dialogs.IsModalOpen && OptionsPanel.Open == null && p.panel == null;
        bool noResultYet = !ui.Toasts.History.Skip(toasts0).Any(h => h.StartsWith("Success:", StringComparison.Ordinal) || h.StartsWith("Error:", StringComparison.Ordinal));
        c.Check(started && closed && noResultYet && Time.frameCount == frame0,
            $"OK started the copy (its toast) and Esc closed the Options dialog in the same frame, before any result (started {started}, closed {closed}, no result yet {noResultYet})");
        var waited = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => ui.Toasts.History.Skip(toasts0).Any(h => h.StartsWith("Success:", StringComparison.Ordinal) || h.StartsWith("Error:", StringComparison.Ordinal)), 20, waited);
        string result = ui.Toasts.History.Skip(toasts0).LastOrDefault(h => h.StartsWith("Success:", StringComparison.Ordinal) || h.StartsWith("Error:", StringComparison.Ordinal));
        c.Check(result != null && result.StartsWith("Success:", StringComparison.Ordinal), "after the Options dialog closed, the copy's result toast appears (" + (result ?? "none in 20 s") + ")");
        yield return PlayModeHarness.WaitFrames(3);
        string ud1 = (string)SettingsJson(file)?["userData"];
        c.Check(ud1 != null && string.Equals(Path.GetFullPath(ud1).TrimEnd('\\', '/'), Path.GetFullPath(OcDest).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase),
            "the settings file's userData names the destination (before " + (ud0 ?? "absent") + ", after " + (ud1 ?? "absent") + ")");
        int copied = OcSeeds.Count(s => File.Exists(Path.Combine(OcDest, s.Replace('/', Path.DirectorySeparatorChar))));
        c.Check(copied == OcSeeds.Length, $"the seeded work files are in the destination ({copied} of {OcSeeds.Length})");
    }

    static JObject SettingsJson(string file)
    {
        try { return File.Exists(file) ? JObject.Parse(File.ReadAllText(file)) : null; }
        catch (Exception) { return null; }
    }
}
