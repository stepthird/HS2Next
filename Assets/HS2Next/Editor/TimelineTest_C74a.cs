// TimelineTest.play's part of the owner's hand checks 4 and 5 of the code review of 2026-11-14 (Phase 7.4a package C):
// Play_X_HandChecks, a part of TimelineTest.RunPlay (play mode, graphics, the app with the UI). A new scene without any character
// (the frames show the empty view only); the Export frames dialog is opened with ui.action timeline.export and driven with
// ui.input; judged by the recorder's folder and the files it wrote (counted by name, read as nothing else, then deleted) and by
// the resolved style of the dialog's elements.
//   HC4  the folder field is delayed: Return in it commits its value (a first folder A); then a second folder B is typed without
//        Return and «Start» is clicked: the click takes the focus from the field before its change event arrives, and the
//        recording writes into B, not into A (review fix P070#4: Start read the folder of the last change event); the recording
//        is stopped at once with record.stop and its first frames are counted there. Return typed in the field does not start the
//        recording (the field keeps the key from the dialog's accept: the lead's named finding F-C1 of 7.4a); it is reported, not
//        judged. While F-C1 stands this check cannot tell P070#4 from the code before it (seen 2026-11-24: the click's focus change
//        commits the field before Start runs); it becomes discriminating the day Return in the field accepts the dialog.
//   HC5  the measurable part of the dialog's look (review fix P070#5, the Timeline sheet added to the dialog and to the toast's
//        button): the dialog's minimum width is 420 px in its resolved style and its laid-out width at least that, the «Open folder»
//        button of the toast at the end of the recording 8 px left margin. The ffmpeg line's top margin and the note's colour are
//        reported, not judged (the margin reads 2 px without the sheet as well; the look is the owner's).
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using HS2Next.Content;
using HS2Next.Screenshots;
using HS2Next.UI;
using HS2Next.UI.Panels;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class TimelineTest
{
    static IEnumerator Play_X_HandChecks()
    {
        bool want4 = Want("HC4"), want5 = Want("HC5");   // both asked: -only notes the ids a part knows
        if (!want4 && !want5) yield break;
        current = "HC";
        if (UApp == null || UUi == null) { Check("the app with the UI", false); yield break; }
        string rec = Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "timeline", "play_out", "record");
        string folderA = Path.Combine(rec, "hc4_a"), folderB = Path.Combine(rec, "hc4_b");
        HcClearFolder(folderA);
        HcClearFolder(folderB);
        string otherFolder = null;
        try
        {
            rep.AppendLine();
            rep.AppendLine("== HC4 the Export frames dialog: the folder typed last is the recording's folder when «Start» is clicked");
            current = "HC4";
            yield return UOkCall(new { cmd = "ui.action", action = "file.new", args = new { force = true } }, "ui.action file.new {force}: a scene without characters");
            yield return UFrames(3);
            Check("the scene holds no character", UUi.Model.Roots.All(n => n.Kind != HS2Next.Scenes.NodeKind.Chara), UUi.Model.Count + " nodes");
            yield return UOkCall(new { cmd = "ui.action", action = "timeline.export" }, "ui.action timeline.export");
            yield return UFrames(4);
            var dlg = UQ(TimelineExportDialog.DialogId) as TimelineExportDialog;
            var folder = UQ("timeline-export-folder") as TextField;
            if (!Check("the Export frames dialog is open with its folder field", dlg != null && UUi.Dialogs.IsModalOpen && folder != null)) yield break;

            // HC5's dialog part while it is open
            current = "HC5";
            rep.AppendLine();
            rep.AppendLine("== HC5 the dialog's measurable look");
            float minW = dlg.resolvedStyle.minWidth.value, w = dlg.worldBound.width;
            Check("the dialog's minimum width is 420 px (resolved style) and it is laid out at least that wide", Mathf.Abs(minW - 420f) < 0.01f && w >= 419.5f,
                "min-width " + minW.ToString("0.##", CultureInfo.InvariantCulture) + ", width " + w.ToString("0.#", CultureInfo.InvariantCulture));
            var cmdField = UQ("timeline-export-command");
            float mt = cmdField?.resolvedStyle.marginTop ?? -1;
            Info("the ffmpeg line's top margin " + mt.ToString("0.##", CultureInfo.InvariantCulture) + " px (reported: it reads 2 px without the Timeline sheet too, so it cannot tell the fix)");
            var note = UQ("timeline-export-note");
            var size = UQ("timeline-export-size");
            Info("the note's colour " + note?.resolvedStyle.color + ", the size line's " + size?.resolvedStyle.color + " (reported; the look is the owner's)");

            current = "HC4";
            var input = folder.Q(className: TextField.inputUssClassName) ?? folder;
            Vector2 at = input.worldBound.center;
            if (!Check("the folder field's input is under the pointer", HcOn(at, folder), "at " + at)) yield break;
            // A, confirmed with Return: the field takes the value; the dialog does not start (F-C1, reported)
            yield return UPointer(at);
            yield return UFrames(1);
            yield return UCall(new JObject { ["cmd"] = "ui.input", ["events"] = new JArray(
                new JObject { ["type"] = "key", ["key"] = "A", ["mods"] = new JArray("ctrl") },
                new JObject { ["type"] = "text", ["text"] = folderA },
                new JObject { ["type"] = "key", ["key"] = "Return" }), ["frames"] = 1 });
            yield return UFrames(3);
            Check("Return in the folder field commits the field's value (folder A)", HcSame(folder.value ?? "", folderA), "value '" + folder.value + "'");
            Info($"Return in the folder field: the dialog {(UUi.Dialogs.IsModalOpen ? "stays open" : "closed")}, recording {FrameRecorder.IsRecording} (named finding F-C1: the field keeps Return from the dialog's accept)");
            if (FrameRecorder.IsRecording || !UUi.Dialogs.IsModalOpen) { Check("the dialog is still open for the second folder", false); yield break; }
            // B, typed without Return, then «Start»
            yield return UPointer(at);
            yield return UFrames(1);
            yield return UCall(new JObject { ["cmd"] = "ui.input", ["events"] = new JArray(
                new JObject { ["type"] = "key", ["key"] = "A", ["mods"] = new JArray("ctrl") },
                new JObject { ["type"] = "text", ["text"] = folderB }), ["frames"] = 1 });
            yield return UFrames(1);
            Check("folder B typed, not confirmed: the field shows B, its value is still A", folder.text == folderB && HcSame(folder.value ?? "", folderA), "text '" + folder.text + "', value '" + folder.value + "'");
            var start = UQ("dialog-button-start");
            Vector2 sp = start != null ? start.worldBound.center : Vector2.zero;
            if (!Check("«Start» is under the pointer", start != null && HcOn(sp, start), "at " + sp)) yield break;
            yield return UPointer(sp);
            yield return UFrames(6);
            bool recording = FrameRecorder.IsRecording;
            Check("a click on «Start» started a recording and closed the dialog", recording && !UUi.Dialogs.IsModalOpen, "recording " + recording + ", modal " + UUi.Dialogs.IsModalOpen);
            if (!recording) yield break;
            yield return UCall(new { cmd = "record.stop" }, 90);
            string path = (string)ulast?["path"];
            int written = ulast?.Value<int?>("written") ?? -1;
            if (path != null && !HcSame(path, folderB)) otherFolder = path;
            Check("the recording wrote into the folder typed last (B), not into the field's last value (A)", path != null && HcSame(path, folderB), "path " + path);
            int pngs = Directory.Exists(folderB) ? Directory.GetFiles(folderB, "frame_*.png").Length : 0;
            int inA = Directory.Exists(folderA) ? Directory.GetFiles(folderA, "frame_*.png").Length : 0;
            Check("its first frames are there: record.stop's written = the frame files in B, at least 1; none in A", written >= 1 && pngs == written && inA == 0, "written " + written + ", files in B " + pngs + ", in A " + inA);
            Measure($"HC4: {written} frames written before the stop ({FrameRecorder.Current?.Width} x {FrameRecorder.Current?.Height})");

            // HC5's toast part: the toast at the end of a recording started from the UI carries «Open folder»
            current = "HC5";
            yield return UFrames(3);
            var btn = UQ("toast-open-folder");
            float ml = btn?.resolvedStyle.marginLeft ?? -1;
            Check("the toast's «Open folder» button has the Timeline sheet's 8 px left margin", btn != null && btn.ClassListContains("hs-tl__toastbtn") && Mathf.Abs(ml - 8f) < 0.01f,
                btn == null ? "no button" : "margin-left " + ml.ToString("0.##", CultureInfo.InvariantCulture));
        }
        finally
        {
            if (FrameRecorder.IsRecording) FrameRecorder.Current.Stop();
            while (UUi?.Dialogs != null && UUi.Dialogs.IsModalOpen) UUi.Dialogs.CloseCurrent();
        }
        // the frames are counted, never opened: delete them (also a recording that went elsewhere under this run's output)
        yield return UFrames(10);
        HcClearFolder(folderA);
        HcClearFolder(folderB);
        if (otherFolder != null && Path.GetFullPath(otherFolder).StartsWith(Path.Combine(ContentSettings.ProjectRoot, "Spike", "out"), StringComparison.OrdinalIgnoreCase)) HcClearFolder(otherFolder);
    }

    /// <summary>True when the panel point picks <paramref name="e"/> or an element inside it.</summary>
    static bool HcOn(Vector2 p, VisualElement e)
    {
        var picked = UiHost.Current?.Root?.panel?.Pick(p) as VisualElement;
        for (var x = picked; x != null; x = x.hierarchy.parent) if (x == e) return true;
        return false;
    }

    static bool HcSame(string a, string b)
    {
        try { return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); }
        catch (Exception) { return false; }
    }

    /// <summary>Deletes a recording folder's frame_*.png and record.json and the folder when it is empty then (not recursive).</summary>
    static void HcClearFolder(string folder)
    {
        try
        {
            if (!Directory.Exists(folder)) return;
            foreach (var f in Directory.GetFiles(folder, "frame_*.png")) File.Delete(f);
            string j = Path.Combine(folder, "record.json");
            if (File.Exists(j)) File.Delete(j);
            if (Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
        }
        catch (Exception e) { Warn("the recording folder could not be cleared: " + e.Message); }
    }
}
