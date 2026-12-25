// ScriptTest's capture part (Phase 6.9 package X): Play_X_Capture, a part of ScriptTest.RunPlay
// (play mode, graphics). Every capture renders each enabled skinned renderer with its skin matrices recalculated for the render
// (CaptureService.SkinScope). Images stay in memory: the files a path writes are read as numbers and deleted at once; nothing is shown.
// The cast are the clothed targets of Tools/targets.json; the animation is dance_00 (a plain row of its list).
//   JR1  BR-Chan dancing, the session held at 60 fps for the screen-rate moments (Application.targetFrameRate 60 with vSyncCount 0; when the
//        median frame delta of those moments is not within 14-20 ms they run again with Time.captureDeltaTime = 1/60, and the row says which
//        ran): each capture through `capture` (6), `screenshot` (6) and a frame recorded at the fixed step (8) equals a render of the same
//        moment with forceMatrixRecalculationPerRender forced on every enabled skinned renderer (made in CaptureEvents.Rendered, before the
//        frame moves on): 0 px over 2 levels at every moment. Present, per moment (as RV3): in CaptureEvents.Starting of the same capture,
//        before its render, a control render with CaptureService.RecalculateSkin false (the test hook); a moment is judged only when its
//        control differs from the forced render on at least 500 px (Step 0's S0-4: 1,386-2,928 at 640 x 360); at least 3 judged moments of a
//        judged path, else FAIL; the others are printed "not judged" with their number. The frame deltas' median and p95 are printed, and per
//        moment the frames since the skinned renderers were last drawn. The Present is judged on the recorded frames (each frame's capture
//        drew them the frame before); a batch Editor session draws nothing between the screen-rate captures (no game view), so their
//        controls show the moment's own pose: the screen-rate Present of capture and screenshot is T's JR4 in the player (printed here).
//   JR2  each renderer's own flag after a capture and a screenshot equals its flag before; the scope switched on every enabled renderer that
//        had it off (CaptureService.LastSkinScopeCount). Present: one renderer had it on before (and keeps it).
//   JX5r the app itself started with bridge.enabled false (launch settings {"bridge": {"enabled": false}}, the real bridge stage): Bridge
//        exists, Listening false, the bridge stage's line "in-process (no listener)"; a recording writes its 5 frames on the host's late
//        point, not FrameRecorderDriver's (no driver object exists before, during or after).
//   JR6  the mosaic rule itself on a moving member through the capture paths (as RV3, MosaicTest's fixture: BR-Chan, clothes hidden, a body
//        composite with marker cells inside the patches' UV; HERO107 with N_dan on and a marker checker on the members' texture): each walks
//        8 units along z = 2 by obj.moveTo (obj.transform steps while obj.moveTo is not registered) while dance_00 plays; the view 16 units
//        from the member, at each moment the one of nine (along its normal - HERO107: a fixed direction in the hips' frame -, four 40 degrees
//        off it, four 70 degrees off it) that shows the member most by the footprint alone, before any marker is read (for capture and
//        screenshot in the frame before the capture, for the recording in each frame for the next; each moment prints its view and the
//        footprint it was chosen by); 24 moments each through `capture`, `screenshot` and a frame
//        recorded at the fixed step (every third of 72), for (a) (the wide pass off) and (b) (on); at each moment, in its frame: the member's
//        footprint from a render of the members alone with the capture's camera, eroded 1 px; (a) the left-out control (the members drawn
//        unlit with the marker) and the blocks of the capture's camera step; (b) the coverage (the wide pass's debug view) and the render
//        with the wide pass off. (a): 0 marker pixels in the footprint, every drawn member's block >= F. (b): the coverage holds the
//        footprint dilated by 1.5 blocks; the changed pixels form flat blocks of the group's grid; the wide pass was enqueued in the
//        capture's own render (counted between its Starting and Rendered; each (b) moment prints that count, the capture frame's groups,
//        the pass's last frame, the first group's layers and rectangle, and the coverage render's count; and for the capture's renders and
//        for the coverage render: which gate of MosaicWideFeature.AddRenderPasses each render stopped at, what MosaicWidePass.RecordRenderGraph
//        did, the frame and groups the last gate saw, the quarter pass's scissor and draws, and from a copy of the last recorded masks the
//        member pixels drawn, those visible, those under the blended layers at Theta or more and those outside the scissor, the 3D
//        members' visible pixels and the blocks of the first group's grid that seed by the occupancy rule, with the branch that reading
//        names; a judged moment whose visible member pixels are under half its footprint, or whose reading fails the (b) rule in the handler, is
//        rendered three more times in its frame (as is, without the layer pass, as is) and its line names what those renders read and the
//        z row of the capture render's view-projection, XJr6VpNote). Present: a moment under 150 px of
//        footprint is not judged; at least 20 judged per path and method; with (a) left out the marker shows in the footprint at every
//        judged moment; the member moved at least 5 units over the walk.
//   JR6s (only with -jr6Stress <N>, and -only naming JR6s or no -only): JR6's (b) moment N times in a row on BR-Chan (JR6's fixture, the wide pass
//        on, the gradient composite), after the walk's obj.moveTo to its end has finished (obj.transform to the end without obj.moveTo), dance_00
//        playing on the running clock; each moment as a moment of JR6's capture and screenshot walks (XJr6Shot: the view chosen of nine by the
//        footprint alone, camera.set, the `capture` or `screenshot` command, its file read and deleted, then 2 frames; -jr6Route capture (default),
//        screenshot or alternate), read by the same Rendered handler (XJr6Reader, XJr6Read) and judged by XJr6Judge into a tally of its own: a
//        moment fails when the reading or the picture is missing, the wide pass did not run in the capture, a pixel of the dilated footprint is
//        uncovered, a block is mixed or a judged moment changed no block (XJr6Verdict's (b) condition on one moment); a moment under the least
//        footprint is not judged. A failing moment prints its judge line, the state read in its Rendered handler (frame, clock, the body's
//        animation and normalized time, the members' bounds centres, the hips, the view camera) and the same command repeated 3 times at once
//        without a new view, each judged; the run stops after 5 failing moments, or at a request that waits over 60 s (a failing moment). A progress line every 250 moments, the report so far written
//        under the not-finished header at each progress line and failing moment, and the line "JR6 stress: N moments, F failing". One check:
//        0 failing moments, at least one judged, all N run. ScriptTest.RunPlay lengthens the play-mode guard by 2 s per moment.
//   JR6r (only with -jr6Replay <N>, and -only naming JR6r or no -only; -jr6ReplaySubject hero | br | both, both when absent): JR6's fixture
//        (wide pass on, the gradient composite on BR-Chan, the checker on HERO107's members), rendered through CaptureService.RenderSync
//        (960 x 540, aa none, no frame) with the view camera placed directly before each render. (1) No render: over 4,000 camera poses
//        around the view of jr6_026 m13, element m23 of a hidden camera's Camera.cullingMatrix and of the managed product P * V against the
//        same sum with every product and partial sum rounded to float and the sum rounded once; and how often m23 of
//        GL.GetGPUProjectionMatrix(P, true) * V (managed) is farther than its float-sequential sum (XJr6VpM23). (2) jr6_026 m13 on HERO107:
//        dance_00's time set and pinned at 5.80485, the root x moved until the hips' x is 0.8820, the view camera at (2.1182, 14.0969,
//        17.2745), euler (18.9327, 181.1507, 0), fov 23 (the log's four decimals). (3) N samples split over the subjects, in blocks of 24:
//        still blocks (obj.transform to x = -4 + 8 frac(0.618 i) at z 2, yaw 90, the time set and pinned at 5 + (i + 0.5) / n, n the still
//        samples of the subject) and moving blocks (the time running, obj.moveTo to the far end of the walk in 2.4 s, a sample every 3
//        frames); each sample aims the view 16 units from the member's centre along one of JR6's nine directions (i mod 9), reads the
//        footprint, renders that pose, then moves the camera along its axis in steps of 4e-6 units (at most 40,000) to the first pose whose
//        managed m23 is farther than the float-sequential one and to the first whose is nearer, and renders the farther pose twice (the
//        product, and MosaicWidePass.DiagnosticManagedMatrix) and the nearer pose once (the product). A judged render (footprint at least 150
//        px) is lost when its visible member pixels are under half the footprint; every lost render prints its state and XJr6VpNote. A
//        progress line every 250 samples; the classes and lost counts per kind; how many farther product renders recorded the pass with the
//        hidden camera's view and projection bit for bit (none: the verdict is undecided); a verdict line. One check: 0 lost or unread product renders,
//        at least one judged, all N run.
// The app runs on the row's port (or -port).
// Play_S_Thumbs (Phase 6.10 package S): every thumbnail renders under CaptureService.SkinScope (ThumbnailCapture).
// A batch Editor session draws nothing between renders, so where a moment needs the frame's draw before it (a step, the Front framing's default pose),
// a plain render of the scene thumbnail with the test hook off stands for it, in the same engine frame.
//   YT1  BR-Chan on dance_00 at speed 1, 24 moments each through (i) the scene thumbnail after one scene step (1/30 s) in the same engine frame (the
//        clock paused for these moments, as a step steps a paused clock only: each moment's step taken, else it is missing, and the hand's travel printed;
//        on a new scene's own view, as Step 0's thumbstep; the other paths on JR1's view of the whole figure), (ii) the
//        scene thumbnail at a command's point (scene.save {thumb: render}: SceneOps.ThumbnailRenderer read in place during the command), (iii) the card
//        thumbnail in the Front and (iv) the View framing (StudioOps.RenderCharaThumbnail, the save's texture): each equals a render of the same moment
//        with forceMatrixRecalculationPerRender forced on every enabled skinned renderer, 0 px over 2 levels. Present: with CaptureService.RecalculateSkin
//        false (the test hook) the stepped scene thumbnail differs from the forced render on at least 30,000 px and the Front framing on at least 20,000
//        px at 3 moments or more each; (ii) and (iv) print their hook-off numbers and the right hand's motion between the moments (at least 1 unit).
//   YT2  each renderer's own flag after a scene thumbnail and a Front and a View card thumbnail equals its flag before; the scope switched on every
//        enabled renderer that had it off (the scene thumbnail and the View framing; the Front framing's count is printed: its default pose may release
//        option items first). Present: one renderer had it on before (and keeps it).
//   YT3  the mosaic rule itself on a moving member through the scene thumbnail (JR6's fixture and walk; 504 x 704): at each of 24 moments, in its frame,
//        the view chosen of nine by the footprint alone, the scene thumbnail rendered, then its readings: the member's footprint with the thumbnail's
//        camera (eroded 1 px), the blocks of the thumbnail camera's step, (a) the left-out control, (b) the coverage and the render with the wide pass
//        off. (a): 0 marker pixels in the footprint, every drawn member's block >= F; (b): the coverage holds the footprint dilated by 1.5 blocks, the
//        changed pixels form flat blocks. Present: a moment under 150 px of footprint is not judged, at least 20 judged, else nothing is judged and the
//        row says so; with (a) left out the marker shows in the footprint at every judged moment; the member moved at least 5 units over the walk.
//   YT4  a paused BR-Chan: the scene thumbnail and the View card thumbnail byte-equal with the scope and with the test hook off. Present: the Front card
//        thumbnail of the same paused character differs between the two on at least 20,000 px.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2Next;
using HS2Next.Api.Plugins;
using HS2Next.App;
using HS2Next.Chara;
using HS2Next.Chara.Mosaic;
using HS2Next.Scenes.Runtime;
using HS2Next.Screenshots;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static partial class ScriptTest
{
    const int XW = 640, XH = 360, XLevels = 2, XLeastStale = 500;

    static IEnumerator Play_X_Capture()
    {
        bool stress = Jr6StressMoments > 0, replay = Jr6ReplaySamples > 0;
        if (!WantAny("JR1", "JR2", "JX5r", "JR6") && !(stress && Want("JR6s")) && !(replay && Want("JR6r"))) yield break;
        current = "X_Capture";
        if (!Check("X: a graphics device", SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, SystemInfo.graphicsDeviceType.ToString())) yield break;
        if (WantAny("JR1", "JR2", "JR6") || (stress && Want("JR6s")) || (replay && Want("JR6r")))
        {
            yield return PStartApp();
            var app = AppCore.Current;
            if (!Check("X: the app runs with its bridge and runtime", app != null && app.Stage == AppStage.Ready && app.Bridge != null && app.Runtime != null, app?.StageName ?? "none")) yield break;
            CaptureEvents.Rendered += XOnRendered;
            CaptureEvents.Starting += XOnStarting;
            try
            {
                if (POpen("JR1", "a capture of a moving character equals a render with forced recalculation (capture, screenshot, recorded frame)")) yield return XJr1(app);
                if (POpen("JR2", "each renderer's own flag comes back after a capture")) yield return XJr2(app);
                if (POpen("JR6", "the mosaic rule on a moving member through capture, screenshot and a recorded frame")) yield return XJr6(app);
                if (stress && POpen("JR6s", $"JR6's (b) moment {Jr6StressMoments} times on BR-Chan at the walk's end ({Jr6StressRoute})")) yield return XJr6Stress(app);
                if (replay && POpen("JR6r", $"JR6's (b) mask replayed at jr6_026 m13 and over {Jr6ReplaySamples} sampled poses ({Jr6ReplaySubject})")) yield return XJr6Replay(app);
            }
            finally
            {
                CaptureEvents.Rendered -= XOnRendered;
                CaptureEvents.Starting -= XOnStarting;
                xArmed = null;
                xStarting = null;
                CaptureService.RecalculateSkin = true;
                if (FrameRecorder.IsRecording) FrameRecorder.Current.Stop();
            }
            yield return PStopApp();
        }
        if (POpen("JX5r", "bridge.enabled false: a recording takes the host's late point")) yield return XJx5r();
    }

    // ------------------------------------------------------------ the reference render of a capture's moment

    /// <summary>Called in CaptureEvents.Rendered (the capture's frame, right after its render) while armed; null = not armed.</summary>
    static Action<CaptureInfo> xArmed;

    static void XOnRendered(CaptureInfo info)
    {
        var a = xArmed;
        if (a == null) return;
        try { a(info); }
        catch (Exception e) { xHandlerErrors.Add(e.GetType().Name + ": " + e.Message); }
    }

    static readonly List<string> xHandlerErrors = new List<string>();

    /// <summary>Called in CaptureEvents.Starting (the capture's frame, right before its render) while armed; null = not armed.</summary>
    static Action<CaptureInfo> xStarting;

    static void XOnStarting(CaptureInfo info)
    {
        var a = xStarting;
        if (a == null) return;
        try { a(info); }
        catch (Exception e) { xHandlerErrors.Add(e.GetType().Name + ": " + e.Message); }
    }

    /// <summary>The view rendered now through CaptureService with the test hook off (each renderer as it is: the late point's skin); in memory.</summary>
    static Color32[] XHookOffRender(AppCore app, int w, int h, string aa, bool frame)
    {
        bool was = CaptureService.RecalculateSkin;
        CaptureService.RecalculateSkin = false;
        try
        {
            var view = app.Runtime.GetPart<SceneViewCamera>()?.Camera;
            return XDecode(CaptureService.RenderSync(app.Runtime, view, new CaptureRequest { Width = w, Height = h, Aa = aa, Frame = frame, MaxPixels = CaptureLimits.HardMaxPixels }).Png);
        }
        finally { CaptureService.RecalculateSkin = was; }
    }

    /// <summary>The view rendered now through CaptureService with forceMatrixRecalculationPerRender on every enabled skinned renderer (each
    /// renderer's flag put back after); the PNG decoded in memory.</summary>
    static Color32[] XForcedRender(AppCore app, int w, int h, string aa, bool frame)
    {
        var smrs = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(s => s && s.enabled).ToArray();
        var saved = smrs.Select(s => s.forceMatrixRecalculationPerRender).ToArray();
        try
        {
            foreach (var s in smrs) s.forceMatrixRecalculationPerRender = true;
            var view = app.Runtime.GetPart<SceneViewCamera>()?.Camera;
            var res = CaptureService.RenderSync(app.Runtime, view, new CaptureRequest { Width = w, Height = h, Aa = aa, Frame = frame, MaxPixels = CaptureLimits.HardMaxPixels });
            return XDecode(res.Png);
        }
        finally { for (int i = 0; i < smrs.Length; i++) if (smrs[i]) smrs[i].forceMatrixRecalculationPerRender = saved[i]; }
    }

    static Color32[] XDecode(byte[] png)
    {
        if (png == null) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try { return t.LoadImage(png) ? t.GetPixels32() : null; }
        finally { Object.Destroy(t); }
    }

    static Color32[] XReadAndDelete(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        var px = XDecode(File.ReadAllBytes(path));
        File.Delete(path);
        return px;
    }

    /// <summary>Pixels whose largest channel difference is over <see cref="XLevels"/>; -1 when either image is missing or the sizes differ.</summary>
    static int XDiff(Color32[] a, Color32[] b, out int most)
    {
        most = 0;
        if (a == null || b == null || a.Length != b.Length) return -1;
        int n = 0;
        for (int i = 0; i < a.Length; i++)
        {
            int d = Math.Max(Math.Abs(a[i].r - b[i].r), Math.Max(Math.Abs(a[i].g - b[i].g), Math.Abs(a[i].b - b[i].b)));
            if (d > XLevels) n++;
            if (d > most) most = d;
        }
        return n;
    }

    /// <summary>A recording's folder emptied and removed (frames and record.json only; under the app's output root).</summary>
    static void XRemoveRecord(string folder)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
        if ((new DirectoryInfo(folder).Attributes & FileAttributes.ReparsePoint) != 0) return;
        foreach (var f in Directory.GetFiles(folder)) File.Delete(f);
        if (Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
    }

    // ------------------------------------------------------------ JR1

    sealed class XMoment
    {
        public string Path;
        public int Frame, SinceDrawn = -1;
        public float Dt;
        public Color32[] Control, Reference;
    }

    // the frame of the last camera render outside JR1's own control render: what drew the skinned renderers last (the player's main camera
    // draws every frame; a batch Editor session draws nothing between captures)
    static int xLastDrawFrame = -1;
    static bool xInControl;

    static void XOnEndCamera(ScriptableRenderContext c, Camera cam)
    {
        if (!xInControl) xLastDrawFrame = Time.frameCount;
    }

    /// <summary>A scene of BR-Chan dancing (dance_00), the view on her whole figure; the node key, or null.</summary>
    static IEnumerator XDancer(AppCore app, string[] key)
    {
        key[0] = null;
        yield return PCall(app, new { cmd = "scene.new" });
        yield return PCall(app, new { cmd = "chara.load", path = femaleRel, sex = "female" });
        string k = Key(pLast);
        if (!Check("X: BR-Chan loads", POk && k != null, Short(pLastText))) yield break;
        yield return PCall(app, new { cmd = "chara.anime", key = k, group = 11, category = 5, no = 0, speed = 1f, loop = true });
        if (!Check("X: dance_00 plays (a plain row of Tools/targets.json)", POk, Short(pLastText))) yield break;
        yield return PCall(app, new { cmd = "camera.set", target = new[] { 0f, 8f, 0f }, rot = new[] { 5f, 180f, 0f }, dist = 42f, fov = 23f });
        yield return PFrames(23);
        key[0] = k;
    }

    static double XMedian(List<float> v) { if (v.Count == 0) return 0; var s = v.OrderBy(x => x).ToList(); return s[s.Count / 2]; }
    static double XP95(List<float> v) { if (v.Count == 0) return 0; var s = v.OrderBy(x => x).ToList(); return s[Math.Min(s.Count - 1, (int)Math.Ceiling(0.95 * s.Count) - 1)]; }

    /// <summary>The screen-rate moments of JR1: <paramref name="n"/> captures through <paramref name="path"/> (capture or screenshot), each armed
    /// with its control (Starting) and its forced render (Rendered); the moments land in <paramref name="into"/> with the capture's pixels.</summary>
    static IEnumerator XJr1Screen(AppCore app, string path, int n, string tag, List<(XMoment m, Color32[] px)> into)
    {
        var moments = new Dictionary<int, XMoment>();
        XJr1Arm(app, moments);
        try
        {
            for (int i = 0; i < n; i++)
            {
                if (path == "capture") yield return PCall(app, new { cmd = "capture", name = "x_jr1_" + tag + i, width = XW, height = XH, aa = "none", frame = false });
                else yield return PCall(app, new { cmd = "screenshot", name = "x_jr1_s" + tag + i, mode = "custom", width = XW, height = XH, supersample = 1, frame = false });
                string file = (string)pLast?["path"];
                var px = XReadAndDelete(file);
                var m = moments.Values.FirstOrDefault(x => string.Equals(x.Path, file, StringComparison.OrdinalIgnoreCase));
                into.Add((m, px));
                yield return PFrames(7);
            }
        }
        finally { xArmed = null; xStarting = null; }
    }

    /// <summary>Arms the handlers of one capture's moment: the hook-off control before its render, the forced render after it.</summary>
    static void XJr1Arm(AppCore app, Dictionary<int, XMoment> moments)
    {
        xStarting = info =>
        {
            string aa = info.Kind == CaptureKind.Capture ? CaptureService.None : CaptureService.Smaa;
            var m = new XMoment { Path = info.Path, Frame = Time.frameCount, Dt = Time.deltaTime, SinceDrawn = xLastDrawFrame < 0 ? -1 : Time.frameCount - xLastDrawFrame };
            xInControl = true;
            try { m.Control = XHookOffRender(app, info.Width, info.Height, aa, info.DrawsFrame); }
            finally { xInControl = false; }
            moments[info.Id] = m;
        };
        xArmed = info =>
        {
            if (!moments.TryGetValue(info.Id, out var m)) return;
            string aa = info.Kind == CaptureKind.Capture ? CaptureService.None : CaptureService.Smaa;
            m.Reference = XForcedRender(app, info.Width, info.Height, aa, info.DrawsFrame);
        };
    }

    static IEnumerator XJr1(AppCore app)
    {
        var key = new string[1];
        yield return XDancer(app, key);
        if (key[0] == null) yield break;
        xHandlerErrors.Clear();
        int rate0 = Application.targetFrameRate, vsync0 = QualitySettings.vSyncCount;
        float capture0 = Time.captureDeltaTime;
        var results = new Dictionary<string, List<(XMoment m, Color32[] px)>>();
        string mode = null;
        xLastDrawFrame = -1;
        RenderPipelineManager.endCameraRendering += XOnEndCamera;
        try
        {
            // the screen-rate moments at 60 fps: the target frame rate first; the fixed delta when the session does not honour it
            foreach (var attempt in new[] { "Application.targetFrameRate 60 (vSyncCount 0)", "Time.captureDeltaTime 1/60" })
            {
                if (attempt.StartsWith("Application"))
                {
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = 60;
                    Time.captureDeltaTime = capture0;
                }
                else
                {
                    Application.targetFrameRate = rate0;
                    QualitySettings.vSyncCount = vsync0;
                    Time.captureDeltaTime = 1f / 60f;
                }
                yield return PFrames(11);
                var cap = new List<(XMoment, Color32[])>();
                var shot = new List<(XMoment, Color32[])>();
                yield return XJr1Screen(app, "capture", 6, attempt.StartsWith("Application") ? "t" : "c", cap);
                yield return XJr1Screen(app, "screenshot", 6, attempt.StartsWith("Application") ? "t" : "c", shot);
                var dts = cap.Concat(shot).Where(x => x.Item1 != null).Select(x => x.Item1.Dt * 1000f).ToList();
                double med = XMedian(dts), p95 = XP95(dts);
                Info($"JR1 screen-rate moments with {attempt}: frame delta median {med:F1} ms, p95 {p95:F1} ms over {dts.Count} moments");
                if (med >= 14 && med <= 20)
                {
                    mode = attempt;
                    results["capture"] = cap;
                    results["screenshot"] = shot;
                    Measure($"JR1 screen rate held by {attempt}: frame delta median {med:F1} ms, p95 {p95:F1} ms");
                    break;
                }
                Info($"JR1: {attempt} did not hold the frame delta within 14-20 ms; these moments are not judged");
            }
            Time.captureDeltaTime = capture0;
            Application.targetFrameRate = rate0;
            QualitySettings.vSyncCount = vsync0;
            if (!Check("JR1: the screen-rate moments ran at 60 fps (frame delta median within 14-20 ms)", mode != null, "")) yield break;
            yield return PFrames(3);

            // a recording at the fixed step: 8 frames
            var moments = new Dictionary<int, XMoment>();
            XJr1Arm(app, moments);
            int ids0 = CaptureEvents.LastId;
            yield return PCall(app, new { cmd = "record.start", path = "record/x_jr1", width = XW, height = XH, fps = 30, frames = 8, overwrite = true });
            string folder = (string)pLast?["path"];
            var rec = new List<(XMoment, Color32[])>();
            if (Check("JR1: record.start", POk && folder != null, Short(pLastText)))
            {
                float until = Time.realtimeSinceStartup + 60f;
                while (Time.realtimeSinceStartup < until)
                {
                    yield return PCall(app, new { cmd = "record.status" });
                    if (pLast?.Value<bool?>("recording") == false && (int?)pLast["written"] == (int?)pLast["frames"]) break;
                    yield return PFrames(2);
                }
                xArmed = null; xStarting = null;
                foreach (var kv in moments.Where(kv => kv.Key > ids0 && kv.Value.Path != null && kv.Value.Path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)).OrderBy(kv => kv.Key))
                    rec.Add((kv.Value, XDecodeFile(kv.Value.Path)));
                XRemoveRecord(folder);
            }
            results["record"] = rec;
        }
        finally
        {
            xArmed = null; xStarting = null;
            RenderPipelineManager.endCameraRendering -= XOnEndCamera;
            Time.captureDeltaTime = capture0;
            Application.targetFrameRate = rate0;
            QualitySettings.vSyncCount = vsync0;
        }
        foreach (var path in new[] { "capture", "screenshot", "record" })
        {
            var l = results[path];
            int want = path == "record" ? 8 : 6, judged = 0, bad = 0;
            var lines = new List<string>();
            for (int i = 0; i < l.Count; i++)
            {
                var (m, px) = l[i];
                int d = m == null ? -1 : XDiff(px, m.Reference, out int most);
                int c = m == null ? -1 : XDiff(m.Control, m.Reference, out int cmost);
                if (d != 0) bad++;
                bool judge = c >= XLeastStale;
                if (judge) judged++;
                lines.Add($"m{i} frame {m?.Frame} dt {(m?.Dt ?? 0) * 1000f:F1} ms, frames since the skinned renderers were last drawn {m?.SinceDrawn}: capture {d} px, control {c} px{(judge ? "" : " (not judged)")}");
            }
            Check($"JR1 {path}: each capture equals the forced render of its moment (0 px over {XLevels} levels; {l.Count} of {want} moments)", l.Count == want && bad == 0, string.Join("; ", lines));
            if (path == "record")
                Check($"JR1 {path}: Present: the hook-off control of the moment differs from it on at least {XLeastStale} px at {judged} judged moments (at least 3)", judged >= 3, $"{judged} judged of {l.Count}");
            else
                Info($"JR1 {path}: the screen-rate Present is T's JR4 in the player: this batch Editor session draws nothing between captures, so the hook-off control is the moment's own pose ({judged} of {l.Count} moments over {XLeastStale} px)");
            foreach (var s in lines) Info($"JR1 {path} {s}");
            Measure($"JR1 {path}: {judged} judged of {l.Count}; " + string.Join(", ", lines.Select(s => s.Substring(s.IndexOf(':') + 2))));
        }
        if (xHandlerErrors.Count > 0) Check("JR1: the control and reference renders ran", false, string.Join("; ", xHandlerErrors.Take(3)));
        Info("JR1: skinned renderers switched on by the last capture's scope: " + CaptureService.LastSkinScopeCount + "; the screen-rate moments ran with " + mode);
    }

    static Color32[] XDecodeFile(string path) => path != null && File.Exists(path) ? XDecode(File.ReadAllBytes(path)) : null;

    // ------------------------------------------------------------ JR2

    static IEnumerator XJr2(AppCore app)
    {
        var key = new string[1];
        yield return XDancer(app, key);
        if (key[0] == null) yield break;
        var smrs = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(s => s && s.enabled).ToArray();
        if (!Check("JR2: enabled skinned renderers in the scene", smrs.Length > 1, smrs.Length + "")) yield break;
        var chosen = smrs.FirstOrDefault(s => !s.forceMatrixRecalculationPerRender) ?? smrs[0];
        bool chosenWas = chosen.forceMatrixRecalculationPerRender;
        chosen.forceMatrixRecalculationPerRender = true;
        try
        {
            var before = smrs.Select(s => s.forceMatrixRecalculationPerRender).ToArray();
            int off = before.Count(b => !b);
            foreach (var (cmd, req) in new (string, object)[]
            {
                ("capture", new { cmd = "capture", name = "x_jr2", width = XW, height = XH, aa = "none", frame = false }),
                ("screenshot", new { cmd = "screenshot", name = "x_jr2_s", mode = "custom", width = XW, height = XH, supersample = 1, frame = false }),
            })
            {
                yield return PCall(app, req);
                XReadAndDelete((string)pLast?["path"]);
                yield return PFrames(2);
                var after = smrs.Select(s => s && s.forceMatrixRecalculationPerRender).ToArray();
                int changed = Enumerable.Range(0, smrs.Length).Count(i => after[i] != before[i]);
                Check($"JR2 {cmd}: every renderer's flag equals its flag before ({smrs.Length} renderers, {off} off, {smrs.Length - off} on)", POk && changed == 0, $"{changed} changed; {Short(pLastText)}");
                Check($"JR2 {cmd}: Present: the renderer that had it on keeps it ({chosen.name})", chosen && chosen.forceMatrixRecalculationPerRender, "");
                Check($"JR2 {cmd}: the scope switched on every enabled renderer that had it off", CaptureService.LastSkinScopeCount == off, $"{CaptureService.LastSkinScopeCount} switched, {off} off before");
            }
        }
        finally { if (chosen) chosen.forceMatrixRecalculationPerRender = chosenWas; }
    }

    // ------------------------------------------------------------ JX5r

    /// <summary>The app's launch settings with bridge.enabled false (its own UserData and output folder under Spike/out/script).</summary>
    static string XOffLaunch =>
        "{\"app\":{\"autoStart\":true},\"ui\":{\"enabled\":" + (HasArg("-noUi") ? "false" : "true") + ",\"language\":\"en\"},\"userData\":\"Spike/out/script/x_off_userdata\",\"bridge\":{\"enabled\":false,\"port\":" + XPort +
        ",\"outputDir\":\"Spike/out/script/x_off_out\",\"allowQuit\":false}}";

    static IEnumerator XJx5r()
    {
        if (pApp != null) yield return PStopApp();
        XRemove(Path.Combine(XOut, "x_off_userdata"));
        XRemove(Path.Combine(XOut, "x_off_out"));
        int drivers0 = Object.FindObjectsByType<FrameRecorderDriver>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        var args = Environment.GetCommandLineArgs();
        AppSettings s;
        try { s = AppSettings.Load(args, XOffLaunch); }
        catch (Exception e) { Check("JX5r: the app's settings", false, e.Message); s = AppSettings.Defaults(args, XOffLaunch); }
        pApp = AppBootstrap.Start(s);
        float ready = Time.realtimeSinceStartup + 180f;
        while (Time.realtimeSinceStartup < ready && (AppCore.Current == null || AppCore.Current.Stage != AppStage.Ready)) yield return null;
        // the body's early exits end only the body: the app stop and the folder clean-up below always run
        yield return XJx5rBody(AppCore.Current, drivers0);
        yield return PStopApp();
        yield return PFrames(5);
        try { XRemove(Path.Combine(XOut, "x_off_userdata")); XRemove(Path.Combine(XOut, "x_off_out")); }
        catch (Exception e) { Info("JX5r: the run's folders stay: " + e.Message); }
    }

    static IEnumerator XJx5rBody(AppCore app, int drivers0)
    {
        if (!Check("JX5r: the app started with bridge.enabled false", app != null && app.Stage == AppStage.Ready && !app.Settings.Bridge.Enabled, app?.StageName ?? "none")) yield break;
        Check("JX5r: AppCore.Bridge exists, Listening false", app.Bridge != null && !app.Bridge.Listening && !app.Bridge.ManualPump, app.Bridge?.Server.State + "");
        Check("JX5r: the bridge stage's line reads \"" + AppCore.NoListenerSummary + "\"", app.BridgeStageSummary == AppCore.NoListenerSummary, app.BridgeStageSummary ?? "null");
        yield return PCall(app, new { cmd = "record.start", path = "record/x_jx5r", width = 64, height = 36, fps = 30, frames = 5, overwrite = true });
        string folder = (string)pLast?["path"];
        if (!Check("JX5r: record.start in process", POk && folder != null, Short(pLastText))) yield break;
        int drivers1 = Object.FindObjectsByType<FrameRecorderDriver>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        float until = Time.realtimeSinceStartup + 60f;
        while (Time.realtimeSinceStartup < until)
        {
            yield return PCall(app, new { cmd = "record.status" });
            if (pLast?.Value<bool?>("recording") == false && (int?)pLast["written"] == (int?)pLast["frames"]) break;
            yield return PFrames(2);
        }
        int files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.png").Length : 0;
        Check("JX5r: 5 frames written", files == 5 && (int?)pLast?["written"] == 5, $"{files} files, {Short(pLastText)}");
        int drivers2 = Object.FindObjectsByType<FrameRecorderDriver>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        Check("JX5r: the recorder took the host's late point (no FrameRecorderDriver before, during or after)", drivers0 == 0 && drivers1 == 0 && drivers2 == 0, $"drivers {drivers0} / {drivers1} / {drivers2}");
        XRemoveRecord(folder);
    }

    // ------------------------------------------------------------ JR6

    const int Jr6W = 960, Jr6H = 540, Jr6Moments = 24, Jr6LeastJudged = 20, Jr6LeastFootprint = 150, Jr6RecordEvery = 3;
    const float Jr6View = 16f, Jr6Walk = 8f, Jr6Seconds = 2.5f, Jr6LeastMoved = 5f, Jr6Line = 2f;
    static readonly string[] Jr6ViewNames = { "normal", "40 +x", "40 -x", "40 +y", "40 -y", "70 +x", "70 -x", "70 +y", "70 -y" };

    /// <summary>One character of MosaicTest's fixture in the app's scene.</summary>
    sealed class Jr6Fix
    {
        public string Label, Key;
        public bool Male;
        public CharaContext Ctx;
        public MosaicMember Focus;
        public Transform Hips;
        public Vector3 LocalView;
        public Texture Marker, Gradient;
        public readonly List<(Material m, Texture t)> Saved = new List<(Material, Texture)>();

        public Vector3 Centre => MosaicCamera.RegionMatrix(Focus).MultiplyPoint3x4(Focus.Region.Centroid);

        /// <summary>The way the view looks at the member: its normal on BR-Chan, a fixed direction in the hips' frame on HERO107 (as RV3).</summary>
        public Vector3 Normal
        {
            get
            {
                if (Male) return (Hips.rotation * LocalView).normalized;
                var n = MosaicCamera.RegionMatrix(Focus).MultiplyVector(Focus.Region.Normal).normalized;
                return n == Vector3.zero ? Ctx.Root.transform.forward : n;
            }
        }
    }

    /// <summary>What a moment's handler read in the capture's frame, right after its render.</summary>
    sealed class Jr6Moment
    {
        public string Path;
        public bool[] Fp;
        public int Fpn, Drawn, Under, W, H;
        public float Floor, LeastBlock = float.MaxValue;
        public bool CaptureFrame;
        public Color32[] Control, Cover, Off;
        public List<MosaicWideGroup> Groups;
        public Vector3 Centre;
        /// <summary>The view chosen for this moment (an index of Jr6ViewNames) and the footprint it was chosen by.</summary>
        public int View = -1, ChoiceFp;
        /// <summary>Times the wide pass was enqueued between the capture's Starting and Rendered (its own render; -1: no Starting
        /// seen), times it was enqueued by the coverage render, and the covered pixels of that render over the whole frame.</summary>
        public int CapEnq = -1, CoverEnq = -1, CoverPx = -1;
        /// <summary>The wide pass's gates, recordings and masks in the capture's renders and in the coverage render (null: not read).</summary>
        public XWideProbe CapProbe, CoverProbe;
        /// <summary>What the capture's render left for the wide pass: its camera frame (nested, groups, members), the pass's last
        /// recorded frame (layer opacity read, mask by the depth buffer) and the first group's blended layers.</summary>
        public string WideNote;
        /// <summary>The renders of a lost (b) moment again in its frame and their conclusion (XJr6Lost; null: the moment was not lost).</summary>
        public string LostNote;
    }

    sealed class Jr6Tally
    {
        public int Judged, NotJudged, Missing, Marks, NoCtrl, Under, NoBlock, Uncovered, Blocks, Mixed, NoGroup, LeastFp = int.MaxValue, LeastCtrl = int.MaxValue;
        public float LeastBlockRatio = float.MaxValue, LeastB = float.MaxValue, Moved;
        public Vector3? First;
        public readonly List<string> Lines = new List<string>();
    }

    /// <summary>The wide pass's counters at one point (MosaicWideFeature's gates, MosaicWidePass's recordings, the mask copies).</summary>
    sealed class XWideSnap
    {
        public int Enq, Copies;
        public int[] Skips, Records;

        public static XWideSnap Take() => new XWideSnap
        {
            Enq = MosaicWideFeature.EnqueuedCount,
            Copies = MosaicWidePass.DiagCopies,
            Skips = ((MosaicWideFeature.Skip[])Enum.GetValues(typeof(MosaicWideFeature.Skip))).Select(MosaicWideFeature.SkipCount).ToArray(),
            Records = ((MosaicWidePass.Record[])Enum.GetValues(typeof(MosaicWidePass.Record))).Select(MosaicWidePass.RecordCount).ToArray(),
        };
    }

    /// <summary>What the wide pass did in the renders since a snapshot: the counters' change, the last gate's frame and groups, the last
    /// recording's scissor and draws, and the counts of its mask copies (the copies' pixels are dropped once counted).</summary>
    sealed class XWideProbe
    {
        public int Enq, Copies;
        public int[] Skips, Records;
        public string Camera, RecordCamera, LayerNames;
        public bool FrameNested, LayerPassEnqueued, LayersRead, ByBuffer, LayerCopied;
        public int FrameGroups = -1, FrameMembers = -1, Groups = -1, Layers = -1, LayerDraws = -1, VisibleDraws = -1, FootDraws = -1;
        public Rect Scissor;
        public int MW, MH, M3W, M3H;
        public byte[] MaskS, Mask3, Layer;
        /// <summary>The first wide group's block and anchor when the renders enqueued the pass (LastGroups right after them; B 0: none).</summary>
        public float B;
        public Vector2 Anchor;
        /// <summary>Surface-member pixels drawn (every-pixel mask), visible (the depth-tested mask), under the layers at Theta or more, outside
        /// the quarter pass's scissor, and inside the footprint (as read and with the rows flipped); the 3D members' visible pixels (their mask
        /// has no every-pixel part); the blocks of the first group's grid holding surface-member pixels and those of them whose visible
        /// pixels are at least SeedK of them (the occupancy rule, counted over the block's pixels as the shader does), and the blocks
        /// holding a visible 3D-member pixel (-1: not counted).</summary>
        public int Foot = -1, Visible = -1, LayerOpaque = -1, Outside = -1, InFp = -1, InFpFlipped = -1, Visible3D = -1;
        public int FootBlocks = -1, SeedBlocks = -1, Seed3DBlocks = -1;
        /// <summary>The copy of MosaicWidePass.DiagMembers (every member, 3D and surface: 0.5 every pixel, 1 depth-tested without the layer
        /// clip) and its counts: pixels of every member, those depth-tested visible, footprint pixels holding a member pixel (the row order
        /// that holds more), and footprint pixels whose copied layer opacity is at least Theta in that row order (-1: not counted).</summary>
        public byte[] Members;
        public int MbW, MbH;
        public int MembersAll = -1, MembersVisible = -1, MembersInFp = -1, LayerInFp = -1;
        /// <summary>MosaicWidePass's last recorded view matrix, projection and managed product (read when the renders recorded the pass).</summary>
        public bool HasMatrices;
        public Matrix4x4 PassView, PassProjection, PassManaged;
    }

    static XWideSnap xJr6Snap;

    static byte[] XReadBack(RenderTexture rt, TextureFormat f)
    {
        if (!rt) return null;
        var rq = AsyncGPUReadback.Request(rt, 0, f);
        rq.WaitForCompletion();
        return rq.hasError ? null : rq.GetData<byte>().ToArray();
    }

    /// <summary>The wide pass's state since <paramref name="s0"/>, read right after the renders it is about (later renders change it).</summary>
    static XWideProbe XWideRead(XWideSnap s0)
    {
        if (s0 == null) return null;
        var s1 = XWideSnap.Take();
        var p = new XWideProbe
        {
            Enq = s1.Enq - s0.Enq,
            Copies = s1.Copies - s0.Copies,
            Skips = s1.Skips.Select((v, i) => v - s0.Skips[i]).ToArray(),
            Records = s1.Records.Select((v, i) => v - s0.Records[i]).ToArray(),
        };
        var lc = MosaicWideFeature.LastCamera;
        p.Camera = lc ? lc.name : "none";
        p.FrameNested = MosaicWideFeature.LastFrameNested;
        p.FrameGroups = MosaicWideFeature.LastFrameGroups;
        p.FrameMembers = MosaicWideFeature.LastFrameMembers;
        p.Groups = MosaicWideFeature.LastGroupCount;
        p.Layers = MosaicWideFeature.LastLayerCount;
        p.LayerPassEnqueued = MosaicWideFeature.LastLayerPassEnqueued;
        var wf = MosaicTest.Jr6WideFeature();
        if (wf && wf.Pass != null)
        {
            var rc = wf.Pass.LastCamera;
            p.RecordCamera = rc ? rc.name : "none";
            p.LayersRead = wf.Pass.LastLayers;
            p.ByBuffer = wf.Pass.LastMaskByDepthBuffer;
            p.Scissor = wf.Pass.LastQuarterRect;
            p.VisibleDraws = wf.Pass.LastVisibleDraws;
            p.FootDraws = wf.Pass.LastFootDraws;
        }
        // the layer pass's last recording belongs to these renders only when the last gate enqueued it (else it is an older camera's)
        if (wf && wf.LayerPass != null) p.LayerDraws = p.LayerPassEnqueued && wf.LayerPass.LastRecorded ? wf.LayerPass.LastDraws : 0;
        if (p.Enq > 0 && MosaicWideFeature.LastGroups.Count > 0)
        {
            var g0 = MosaicWideFeature.LastGroups[0];
            p.B = g0.Block; p.Anchor = g0.Anchor;
            var names = MosaicWideFeature.LastGroups.Where(g => g.Layers != null).SelectMany(g => g.Layers).Select(r => r ? r.name : "null").ToList();
            p.LayerNames = names.Count == 0 ? "" : string.Join(", ", names.Take(4)) + (names.Count > 4 ? ", ..." : "");
        }
        if (p.Records[(int)MosaicWidePass.Record.Recorded] > 0)
        {
            p.HasMatrices = true;
            p.PassView = MosaicWidePass.LastView;
            p.PassProjection = MosaicWidePass.LastProjection;
            p.PassManaged = MosaicWidePass.LastManagedViewProj;
        }
        if (p.Copies > 0)
        {
            var ms = MosaicWidePass.DiagMaskS;
            if (ms) { p.MW = ms.width; p.MH = ms.height; p.MaskS = XReadBack(ms, TextureFormat.RGBA32); }
            var m3 = MosaicWidePass.DiagMask;
            if (m3) { p.M3W = m3.width; p.M3H = m3.height; p.Mask3 = XReadBack(m3, TextureFormat.RGBA32); }
            p.LayerCopied = MosaicWidePass.DiagLayerCopied;
            if (p.LayerCopied) p.Layer = XReadBack(MosaicWidePass.DiagLayer, TextureFormat.R8);
            var mb = MosaicWidePass.DiagMembersCopied ? MosaicWidePass.DiagMembers : null;
            if (mb) { p.MbW = mb.width; p.MbH = mb.height; p.Members = XReadBack(mb, TextureFormat.RGBA32); }
        }
        return p;
    }

    /// <summary>The probe's copy of every member counted against the footprint <paramref name="fp"/> (w x h), and the copied layer opacity
    /// over the footprint in the row order the members' copy matches; the members' pixels are dropped.</summary>
    static void XWideCountMembers(XWideProbe p, bool[] fp, int w, int h)
    {
        if (p?.Members == null) return;
        int mw = p.MbW, mh = p.MbH, all = 0, vis = 0, inA = 0, inB = 0;
        bool fit = fp != null && mw == w && mh == h;
        for (int y = 0; y < mh; y++)
            for (int x = 0; x < mw; x++)
            {
                int k = y * mw + x;
                if (4 * k + 3 >= p.Members.Length) continue;
                int v = Math.Max(Math.Max(p.Members[4 * k], p.Members[4 * k + 1]), Math.Max(p.Members[4 * k + 2], p.Members[4 * k + 3]));
                if (v < 64) continue;   // 0.25: no member pixel
                all++;
                if (v >= 192) vis++;   // 0.75: depth-tested visible (1), not only every-pixel (0.5)
                if (fit)
                {
                    if (fp[k]) inA++;
                    if (fp[(h - 1 - y) * w + x]) inB++;
                }
            }
        p.MembersAll = all;
        p.MembersVisible = vis;
        if (fit)
        {
            p.MembersInFp = Math.Max(inA, inB);
            bool flip = inB > inA;
            if (p.LayerCopied && p.Layer != null && p.Layer.Length >= w * h)
            {
                int n = 0;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (fp[y * w + x] && p.Layer[(flip ? h - 1 - y : y) * w + x] >= 192) n++;   // Theta 0.75
                p.LayerInFp = n;
            }
        }
        p.Members = null;
    }

    /// <summary>The probe's mask copies counted against the footprint <paramref name="fp"/> (w x h); the copies' pixels are dropped. The
    /// footprint (as the capture's picture: rows from the bottom, the grid of the groups' anchors) names the copies' row order; the scissor
    /// and the blocks are counted in that order.</summary>
    static void XWideCount(XWideProbe p, bool[] fp, int w, int h)
    {
        XWideCountMembers(p, fp, w, h);
        if (p == null || (p.MaskS == null && p.Mask3 == null)) return;
        int mw = p.MW, mh = p.MH;
        bool layer = p.MaskS != null && p.Layer != null && p.Layer.Length >= mw * mh;
        int foot = 0, vis = 0, lop = 0, inFp = 0, inFpF = 0;
        var footAt = new List<int>();
        if (p.MaskS != null)
            for (int y = 0; y < mh; y++)
                for (int x = 0; x < mw; x++)
                {
                    int k = y * mw + x;
                    if (4 * k + 3 >= p.MaskS.Length) continue;
                    int v = Math.Max(Math.Max(p.MaskS[4 * k], p.MaskS[4 * k + 1]), Math.Max(p.MaskS[4 * k + 2], p.MaskS[4 * k + 3]));
                    if (v < 64) continue;   // 0.25: no member pixel
                    foot++;
                    footAt.Add(k);
                    if (v >= 192) vis++;   // 0.75: a visible pixel (1), not only every-pixel (0.5)
                    if (layer && p.Layer[k] >= 192) lop++;   // Theta 0.75
                    if (fp != null && mw == w && mh == h)
                    {
                        if (fp[k]) inFp++;
                        if (fp[(h - 1 - y) * w + x]) inFpF++;
                    }
                }
        // the 3D members' mask: 1 on a visible pixel only (a 1 x 1 cleared mask when the frame drew no 3D member)
        int vis3 = 0;
        var vis3At = new List<int>();
        if (p.Mask3 != null)
            for (int k = 0; 4 * k + 3 < p.Mask3.Length && k < p.M3W * p.M3H; k++)
            {
                int v = Math.Max(Math.Max(p.Mask3[4 * k], p.Mask3[4 * k + 1]), Math.Max(p.Mask3[4 * k + 2], p.Mask3[4 * k + 3]));
                if (v < 128) continue;
                vis3++;
                vis3At.Add(k);
            }
        bool flipped = inFpF > inFp;
        int outside = 0;
        var r = p.Scissor;
        foreach (int k in footAt)
        {
            int x = k % mw, y = k / mw;
            if (flipped) y = mh - 1 - y;
            float qx = Mathf.Floor(x / 4f), qy = Mathf.Floor(y / 4f);
            if (qx < r.xMin || qx >= r.xMax || qy < r.yMin || qy >= r.yMax) outside++;
        }
        // the first group's blocks (the occupancy rule: a block seeds when its visible surface-member pixels are at least SeedK of its
        // surface-member pixels, or when it holds a visible 3D-member pixel)
        if (p.B > 0f)
        {
            float B = p.B;
            var all = new Dictionary<long, int>();
            var seen = new Dictionary<long, int>();
            var b3 = new HashSet<long>();
            long Key(int x, int y, int rows)
            {
                if (flipped) y = rows - 1 - y;
                long kx = (long)Mathf.Floor((x + 0.5f - p.Anchor.x) / B), ky = (long)Mathf.Floor((y + 0.5f - p.Anchor.y) / B);
                return kx * 1000000 + ky;
            }
            foreach (int k in footAt)
            {
                long key = Key(k % mw, k / mw, mh);
                all[key] = (all.TryGetValue(key, out var n) ? n : 0) + 1;
                int v = Math.Max(Math.Max(p.MaskS[4 * k], p.MaskS[4 * k + 1]), Math.Max(p.MaskS[4 * k + 2], p.MaskS[4 * k + 3]));
                if (v >= 192) seen[key] = (seen.TryGetValue(key, out var s) ? s : 0) + 1;
            }
            foreach (int k in vis3At) b3.Add(Key(k % p.M3W, k / p.M3W, p.M3H));
            p.FootBlocks = all.Count;
            p.SeedBlocks = all.Count(kv => seen.TryGetValue(kv.Key, out var s) && s >= MosaicWidePass.SeedK * kv.Value);
            p.Seed3DBlocks = b3.Count;
        }
        if (p.MaskS != null) { p.Foot = foot; p.Visible = vis; p.LayerOpaque = layer ? lop : -1; p.Outside = outside; }
        if (p.Mask3 != null) p.Visible3D = vis3;
        if (fp != null && mw == w && mh == h && p.MaskS != null) { p.InFp = inFp; p.InFpFlipped = inFpF; }
        p.MaskS = null; p.Mask3 = null; p.Layer = null;
    }

    /// <summary>The branch the probe's numbers name (the first that holds, in the order the pass works).</summary>
    static string XWideBranch(XWideProbe p)
    {
        if (p == null) return "no snapshot before the renders";
        var skipNames = Enum.GetNames(typeof(MosaicWideFeature.Skip));
        var recNames = Enum.GetNames(typeof(MosaicWidePass.Record));
        string gates = string.Join(", ", p.Skips.Select((v, i) => v != 0 ? $"{skipNames[i]} {v}" : null).Where(x => x != null));
        string recs = string.Join(", ", p.Records.Select((v, i) => v != 0 ? $"{recNames[i]} {v}" : null).Where(x => x != null));
        if (p.Enq == 0) return $"NOT ENQUEUED (gates: {(gates.Length > 0 ? gates : "none counted")})";
        if (p.Records[(int)MosaicWidePass.Record.Recorded] == 0) return $"ENQUEUED, NOT RECORDED ({(recs.Length > 0 ? recs : "no recording counted")})";
        if (p.Copies <= 0 || (p.Foot < 0 && p.Visible3D < 0)) return "RECORDED (no mask copy read)";
        int foot = Math.Max(0, p.Foot), vis3 = Math.Max(0, p.Visible3D);
        if (foot == 0 && vis3 == 0) return "RECORDED, THE MASKS HOLD NO MEMBER PIXEL";
        if (vis3 == 0 && p.Outside >= foot) return "RECORDED, EVERY MEMBER PIXEL OUTSIDE THE QUARTER SCISSOR";
        // no seeding block of the first group (or, without its grid, under SeedK of the pixels visible)
        bool noSeed = p.SeedBlocks >= 0 ? p.SeedBlocks == 0 && p.Seed3DBlocks <= 0 : vis3 == 0 && p.Visible < MosaicWidePass.SeedK * foot;
        if (noSeed)
        {
            int lost = foot - Math.Max(0, p.Visible);
            return p.LayersRead && p.LayerOpaque >= 0 && 2 * p.LayerOpaque >= lost
                ? "RECORDED, THE BLENDED-LAYER RULE REMOVED THE SEEDS"
                : "RECORDED, THE MEMBER PIXELS FAILED THE DEPTH TEST";
        }
        if (p.Outside > 0) return "RECORDED WITH SEEDS, PART OF THEM OUTSIDE THE QUARTER SCISSOR";
        return "RECORDED WITH SEEDS (coverage, if lost, was lost after the masks: quarter, occupancy, dilation or composite)";
    }

    static string XWideText(XWideProbe p)
    {
        if (p == null) return "not read";
        var skipNames = Enum.GetNames(typeof(MosaicWideFeature.Skip));
        var recNames = Enum.GetNames(typeof(MosaicWidePass.Record));
        string gates = string.Join(", ", p.Skips.Select((v, i) => v != 0 ? $"{skipNames[i]} {v}" : null).Where(x => x != null));
        string recs = string.Join(", ", p.Records.Select((v, i) => v != 0 ? $"{recNames[i]} {v}" : null).Where(x => x != null));
        var r = p.Scissor;
        return $"{XWideBranch(p)}: enqueued {p.Enq}, gates [{gates}], recordings [{recs}], copies {p.Copies}; last gate on {p.Camera}: nested {p.FrameNested}, " +
            $"{p.FrameGroups} frame group(s), {p.FrameMembers} member(s), {p.Groups} wide group(s), {p.Layers} layer(s){(string.IsNullOrEmpty(p.LayerNames) ? "" : " (" + p.LayerNames + ")")}, " +
            $"layer pass {(p.LayerPassEnqueued ? "enqueued" : "not enqueued")} ({p.LayerDraws} draws); last recording on {p.RecordCamera}: layers read {p.LayersRead}, depth buffer {p.ByBuffer}, " +
            $"scissor {r.x:F0},{r.y:F0} {r.width:F0}x{r.height:F0} quarter texels, draws {p.VisibleDraws} visible / {p.FootDraws} every-pixel; " +
            $"masks {p.MW}x{p.MH}: {p.Foot} member px, {p.Visible} visible, {p.LayerOpaque} under layers >= Theta, {p.Outside} outside the scissor, {p.InFp} in the footprint ({p.InFpFlipped} flipped); " +
            $"3D mask {p.M3W}x{p.M3H}: {p.Visible3D} visible px; first group's grid (block {p.B:F1}, anchor {p.Anchor.x:F0}, {p.Anchor.y:F0}): {p.SeedBlocks} of {p.FootBlocks} surface blocks seed, {p.Seed3DBlocks} 3D blocks";
    }

    static Camera xJr6Cam;
    /// <summary>MosaicWideFeature.EnqueuedCount at the armed capture's Starting (-1: none since the last read).</summary>
    static int xJr6Enq0 = -1;

    static IEnumerator XJr6(AppCore app)
    {
        bool wide0 = MosaicWide.Enabled;
        bool mover = app.Bridge.Server.Commands.Contains("obj.moveTo");
        Info("JR6: the walk " + (mover ? "by obj.moveTo" : "by obj.transform steps (obj.moveTo is not registered in this tree)") + $", {Jr6Walk} units in {Jr6Seconds} s (the recording: {Jr6Moments * Jr6RecordEvery} frames at 30 fps), dance_00 playing; {Jr6Moments} moments a walk, {Jr6W} x {Jr6H}");
        try
        {
            foreach (var (label, rel, sex) in new[] { ("BR-Chan", femaleRel, "female"), ("HERO107", maleRel, "male") })
            {
                var box = new Jr6Fix[1];
                yield return XJr6Fixture(app, label, rel, sex, box);
                var fix = box[0];
                if (fix == null) continue;
                foreach (bool wide in new[] { false, true })
                {
                    MosaicWide.Enabled = wide;
                    if (!fix.Male) MosaicTest.Jr6UseComposite(fix.Ctx, wide ? fix.Gradient : fix.Marker);
                    foreach (var path in new[] { "capture", "screenshot", "record" })
                    {
                        var t = new Jr6Tally();
                        yield return XJr6Walk(app, fix, wide, path, mover, t);
                        XJr6Verdict(fix, wide, path, t);
                    }
                }
                foreach (var (m, tex) in fix.Saved) if (m) m.SetTexture("_MainTex", tex);
            }
        }
        finally
        {
            MosaicWide.Enabled = wide0;
            MosaicWide.DebugView = false;
            MosaicWidePass.DiagnosticCopy = false;
            xArmed = null;
        }
        yield return PCall(app, new { cmd = "scene.new" });
        yield return PFrames(3);
        MosaicTest.Jr6Cleanup();
        xJr6Cam = null;
        XVpCamDrop();
    }

    static IEnumerator XJr6Fixture(AppCore app, string label, string rel, string sex, Jr6Fix[] box)
    {
        box[0] = null;
        yield return PCall(app, new { cmd = "scene.new" });
        yield return PCall(app, new { cmd = "chara.load", path = rel, sex });
        string k = Key(pLast);
        if (!Check($"JR6 {label} loads", POk && k != null, Short(pLastText))) yield break;
        yield return PCall(app, new { cmd = "chara.anime", key = k, group = 11, category = 5, no = 0, speed = 1f, loop = true });
        if (!Check($"JR6 {label}: dance_00 plays", POk, Short(pLastText))) yield break;
        yield return PCall(app, new { cmd = "obj.transform", key = k, pos = new[] { -Jr6Walk / 2f, 0f, Jr6Line }, rot = new[] { 0f, 90f, 0f }, undo = false });
        yield return PFrames(10);
        var ctx = app.Runtime.Charas().FirstOrDefault(c => c.NodeId == k)?.Context;
        if (!Check($"JR6 {label}: the character is built", ctx != null && ctx.Root, "")) yield break;
        bool male = sex == "male";
        MosaicTest.Jr6HideClothes(ctx);
        if (male)
        {
            var nDan = HS2Next.Chara.Edit.EditContext.Find(ctx.Body.transform, "N_dan");
            if (nDan) nDan.gameObject.SetActive(true);
        }
        var fix = new Jr6Fix { Label = label, Key = k, Male = male, Ctx = ctx, Focus = MosaicTest.Jr6Member(ctx, male ? "cm_o_dan00" : "o_mnpb") };
        if (ctx.BodyBones != null && ctx.BodyBones.TryGetValue("cf_J_Hips", out var hips)) fix.Hips = hips;
        if (!Check($"JR6 {label}: the focus member and the hips exist", fix.Focus != null && fix.Hips, "")) yield break;
        if (male)
        {
            fix.LocalView = Quaternion.Inverse(fix.Hips.rotation) * new Vector3(0f, -0.8f, 0.6f).normalized;
            fix.Marker = MosaicTest.Jr6Checker();
            foreach (var mm in MosaicSet.StateOf(ctx).Members)
                foreach (var mat in mm.Renderer.sharedMaterials)
                    if (mat && mat.HasProperty("_MainTex") && !fix.Saved.Exists(x => x.m == mat)) { fix.Saved.Add((mat, mat.GetTexture("_MainTex"))); mat.SetTexture("_MainTex", fix.Marker); }
        }
        else
        {
            fix.Marker = MosaicTest.Jr6MarkerComposite(ctx);
            fix.Gradient = MosaicTest.Jr6GradientComposite(ctx);
        }
        box[0] = fix;
    }

    static object XJr6Step(Jr6Fix fix, float u) => new { cmd = "obj.transform", key = fix.Key, pos = new[] { -Jr6Walk / 2f + Jr6Walk * u, 0f, Jr6Line }, undo = false };

    /// <summary>The nine ways to look at the member (as RV3): its direction, four 40 degrees off it, four 70 degrees off it.</summary>
    static Vector3[] XJr6Views(Vector3 n)
    {
        var x = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
        var y = Vector3.Cross(n, x);
        float c = Mathf.Cos(40f * Mathf.Deg2Rad), s = Mathf.Sin(40f * Mathf.Deg2Rad), c7 = Mathf.Cos(70f * Mathf.Deg2Rad), s7 = Mathf.Sin(70f * Mathf.Deg2Rad);
        return new[]
        {
            n, (c * n + s * x).normalized, (c * n - s * x).normalized, (c * n + s * y).normalized, (c * n - s * y).normalized,
            (c7 * n + s7 * x).normalized, (c7 * n - s7 * x).normalized, (c7 * n + s7 * y).normalized, (c7 * n - s7 * y).normalized,
        };
    }

    static Quaternion XJr6Look(Vector3 d) => Quaternion.LookRotation(-d, Mathf.Abs(d.y) > 0.95f ? Vector3.forward : Vector3.up);

    /// <summary>The view of the nine that shows the member most now, by the footprint alone (members drawn flat, no marker read): its index,
    /// its footprint and the camera.set request that places the view there.</summary>
    static (int view, int fp, object aim) XJr6Choose(AppCore app, Jr6Fix fix, int w, int h)
    {
        var cam = app.Runtime.GetPart<SceneViewCamera>().Camera;
        if (!xJr6Cam) xJr6Cam = MosaicTest.Jr6Camera();
        xJr6Cam.fieldOfView = 23f;
        xJr6Cam.nearClipPlane = cam.nearClipPlane;
        xJr6Cam.farClipPlane = cam.farClipPlane;
        var c = fix.Centre;
        var views = XJr6Views(fix.Normal);
        int best = 0, bestFp = -1;
        for (int i = 0; i < views.Length; i++)
        {
            xJr6Cam.transform.SetPositionAndRotation(c + views[i] * Jr6View, XJr6Look(views[i]));
            int n = 0;
            XForced(() => n = MosaicTest.Jr6Footprint(xJr6Cam, w, h, fix.Ctx).Count(b => b));
            if (n > bestFp) { bestFp = n; best = i; }
        }
        var e = XJr6Look(views[best]).eulerAngles;
        return (best, bestFp, new { cmd = "camera.set", target = new[] { c.x, c.y, c.z }, rot = new[] { e.x, e.y, e.z }, dist = Jr6View, fov = 23f });
    }

    static IEnumerator XJr6Walk(AppCore app, Jr6Fix fix, bool wide, string path, bool mover, Jr6Tally t)
    {
        yield return PCall(app, new { cmd = "obj.transform", key = fix.Key, pos = new[] { -Jr6Walk / 2f, 0f, Jr6Line }, rot = new[] { 0f, 90f, 0f }, undo = false });
        yield return PFrames(3);
        var first = XJr6Choose(app, fix, Jr6W, Jr6H);
        yield return PCall(app, first.aim);
        yield return PFrames(2);
        var moments = new Dictionary<string, Jr6Moment>(StringComparer.OrdinalIgnoreCase);
        int recIndex = 0;
        var chosen = (view: first.view, fp: first.fp);
        var server = app.Bridge.Server;
        xHandlerErrors.Clear();
        xJr6Enq0 = -1;
        xJr6Snap = null;
        MosaicWidePass.DiagnosticCopy = wide;
        xStarting = XJr6Starting(wide);
        var read = XJr6Reader(app, fix, wide, moments, () => chosen);
        xArmed = info =>
        {
            if (path == "record")
            {
                int idx = recIndex++;
                if (!mover) server.SubmitAsync(JsonConvert.SerializeObject(XJr6Step(fix, Mathf.Min(1f, (idx + 1) / (float)(Jr6Moments * Jr6RecordEvery)))));
                if (idx % Jr6RecordEvery == 0)
                {
                    var rm = XJr6Read(app, fix, wide, info);
                    rm.View = chosen.view; rm.ChoiceFp = chosen.fp;
                    moments[info.Path] = rm;
                }
                var next = XJr6Choose(app, fix, info.Width, info.Height);   // the next frame's view, by the footprint alone
                chosen = (next.view, next.fp);
                server.SubmitAsync(JsonConvert.SerializeObject(next.aim));
                return;
            }
            read(info);
        };
        try
        {
            if (path == "record")
            {
                if (mover) yield return PCall(app, new { cmd = "obj.moveTo", key = fix.Key, target = new[] { Jr6Walk / 2f, 0f, Jr6Line }, stop = 0f, time = Jr6Moments * Jr6RecordEvery / 30f });
                yield return PCall(app, new { cmd = "record.start", path = "record/x_jr6", width = Jr6W, height = Jr6H, fps = 30, frames = Jr6Moments * Jr6RecordEvery, overwrite = true });
                string folder = (string)pLast?["path"];
                if (!Check($"JR6 {fix.Label} {(wide ? "(b)" : "(a)")} record: record.start", POk && folder != null, Short(pLastText))) yield break;
                float until = Time.realtimeSinceStartup + 180f;
                while (Time.realtimeSinceStartup < until)
                {
                    yield return PCall(app, new { cmd = "record.status" });
                    if (pLast?.Value<bool?>("recording") == false && (int?)pLast["written"] == (int?)pLast["frames"]) break;
                    yield return PFrames(3);
                }
                xArmed = null;
                int i = 0;
                foreach (var m in moments.Values.OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase)) XJr6Judge(m, XDecodeFile(m.Path), wide, t, i++);
                XRemoveRecord(folder);
            }
            else
            {
                if (mover) yield return PCall(app, new { cmd = "obj.moveTo", key = fix.Key, target = new[] { Jr6Walk / 2f, 0f, Jr6Line }, stop = 0f, time = Jr6Seconds });
                for (int i = 0; i < Jr6Moments; i++)
                {
                    if (!mover) yield return PCall(app, XJr6Step(fix, (i + 1) / (float)Jr6Moments));
                    var shot = new Jr6Shot();
                    yield return XJr6Shot(app, fix, path, true, c => chosen = c, shot);
                    moments.TryGetValue(shot.File ?? "", out var m);
                    XJr6Judge(m, shot.Pic, wide, t, i);
                    yield return PFrames(2);
                }
            }
        }
        finally { xArmed = null; xStarting = null; xJr6Enq0 = -1; xJr6Snap = null; MosaicWidePass.DiagnosticCopy = false; }
        if (xHandlerErrors.Count > 0) Check($"JR6 {fix.Label} {(wide ? "(b)" : "(a)")} {path}: the moments' renders ran", false, string.Join("; ", xHandlerErrors.Take(3)));
    }

    /// <summary>The Starting handler of a JR6 capture: the wide pass's enqueue count and, for (b), its counters, right before the capture's render.</summary>
    static Action<CaptureInfo> XJr6Starting(bool wide) => info => { xJr6Enq0 = MosaicWideFeature.EnqueuedCount; xJr6Snap = wide ? XWideSnap.Take() : null; };

    /// <summary>The Rendered handler of a capture or screenshot moment: the moment read in the capture's frame (XJr6Read), given the view
    /// <paramref name="chosen"/> returns, kept under the capture's path.</summary>
    static Action<CaptureInfo> XJr6Reader(AppCore app, Jr6Fix fix, bool wide, Dictionary<string, Jr6Moment> moments, Func<(int view, int fp)> chosen) => info =>
    {
        var mm = XJr6Read(app, fix, wide, info);
        var c = chosen();
        mm.View = c.view; mm.ChoiceFp = c.fp;
        moments[info.Path] = mm;
    };

    /// <summary>What one capture or screenshot moment left: the view chosen for it (index, footprint, the camera.set request), the file the
    /// command wrote and its pixels (the file deleted), the command's reply and whether a request of the moment ran out of time.</summary>
    sealed class Jr6Shot
    {
        public int View = -1, Fp;
        public object Aim;
        public string File, Reply;
        public Color32[] Pic;
        public bool TimedOut;
    }

    /// <summary>One moment of JR6's capture and screenshot paths: with <paramref name="aim"/>, the view chosen of nine by the footprint alone in
    /// this frame, handed to <paramref name="chose"/> and placed with camera.set; then the `capture` or `screenshot` command; its file read and
    /// deleted. Each request waits at most <paramref name="callSec"/> seconds (PCall's default).</summary>
    static IEnumerator XJr6Shot(AppCore app, Jr6Fix fix, string path, bool aim, Action<(int view, int fp)> chose, Jr6Shot s, double callSec = 300)
    {
        if (aim)
        {
            var pick = XJr6Choose(app, fix, Jr6W, Jr6H);   // in the frame before the capture, by the footprint alone
            s.View = pick.view; s.Fp = pick.fp; s.Aim = pick.aim;
            chose((pick.view, pick.fp));
            yield return PCall(app, pick.aim, callSec);
            if ((string)pLast?["code"] == "timeout") s.TimedOut = true;
        }
        if (path == "capture") yield return PCall(app, new { cmd = "capture", name = "x_jr6", width = Jr6W, height = Jr6H, aa = "none", frame = false }, callSec);
        else yield return PCall(app, new { cmd = "screenshot", name = "x_jr6_s", mode = "custom", width = Jr6W, height = Jr6H, supersample = 1, frame = false }, callSec);
        if ((string)pLast?["code"] == "timeout") s.TimedOut = true;
        s.Reply = pLastText;
        s.File = (string)pLast?["path"];
        s.Pic = XReadAndDelete(s.File);
    }

    /// <summary>Forces forceMatrixRecalculationPerRender on every enabled skinned renderer around <paramref name="a"/> (each flag put back).</summary>
    static void XForced(Action a)
    {
        var smrs = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(s => s && s.enabled).ToArray();
        var saved = smrs.Select(s => s.forceMatrixRecalculationPerRender).ToArray();
        try { foreach (var s in smrs) s.forceMatrixRecalculationPerRender = true; a(); }
        finally { for (int i = 0; i < smrs.Length; i++) if (smrs[i]) smrs[i].forceMatrixRecalculationPerRender = saved[i]; }
    }

    static Jr6Moment XJr6Read(AppCore app, Jr6Fix fix, bool wide, CaptureInfo info)
    {
        var m = new Jr6Moment { Path = info.Path, Centre = fix.Centre, W = info.Width, H = info.Height };
        // read first: every later render of this handler changes the count, the camera frame and the pass's last frame
        m.CapEnq = xJr6Enq0 < 0 ? -1 : MosaicWideFeature.EnqueuedCount - xJr6Enq0;
        xJr6Enq0 = -1;
        if (wide) m.CapProbe = XWideRead(xJr6Snap);
        xJr6Snap = null;
        var f = MosaicCamera.Last;
        m.CaptureFrame = f != null && f.Camera && f.Camera.name == "hs2next_capture_camera";
        if (m.CaptureFrame)
        {
            m.Floor = f.FloorPx;
            foreach (var g in f.Groups)
                foreach (var mm in g.Members)
                {
                    m.Drawn++;
                    if (mm.BlockPx < f.FloorPx) m.Under++;
                    m.LeastBlock = Mathf.Min(m.LeastBlock, mm.BlockPx);
                }
        }
        if (wide)
        {
            m.Groups = new List<MosaicWideGroup>(MosaicWideFeature.LastGroups);
            var wf = MosaicTest.Jr6WideFeature();
            var layers = m.Groups.Count > 0 ? m.Groups[0].Layers : null;
            string frame = m.CaptureFrame ? $"nested {f.Nested}, {f.Groups.Count} group(s), {f.DrawnMembers} member(s)" : "not the capture's (" + (f?.Camera ? f.Camera.name : "none") + ")";
            m.WideNote = $"capture frame: {frame}; pass: layer opacity read {(wf ? wf.Pass.LastLayers.ToString() : "?")}, mask by the depth buffer {(wf ? wf.Pass.LastMaskByDepthBuffer.ToString() : "?")}; " +
                $"layers of the first group {layers?.Count ?? 0}" + (layers != null && layers.Count > 0 ? " (" + string.Join(", ", layers.Take(3).Select(r => r ? r.name : "null")) + ")" : "");
        }
        var view = app.Runtime.GetPart<SceneViewCamera>().Camera;
        if (!xJr6Cam) xJr6Cam = MosaicTest.Jr6Camera();
        xJr6Cam.transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
        xJr6Cam.fieldOfView = view.fieldOfView;
        xJr6Cam.nearClipPlane = view.nearClipPlane;
        xJr6Cam.farClipPlane = view.farClipPlane;
        XForced(() => m.Fp = MosaicTest.Jr6Footprint(xJr6Cam, info.Width, info.Height, fix.Ctx));
        m.Fpn = m.Fp.Count(x => x);
        XWideCount(m.CapProbe, m.Fp, info.Width, info.Height);
        string aa = info.Kind == CaptureKind.Capture ? CaptureService.None : CaptureService.Smaa;
        if (!wide) MosaicTest.Jr6WithoutMosaic(fix.Ctx, fix.Marker, () => m.Control = XForcedRender(app, info.Width, info.Height, aa, false));
        else
        {
            MosaicWide.DebugView = true;
            int e0 = MosaicWideFeature.EnqueuedCount;
            var c0 = XWideSnap.Take();
            try { m.Cover = XForcedRender(app, info.Width, info.Height, aa, false); }
            finally { MosaicWide.DebugView = false; }
            m.CoverEnq = MosaicWideFeature.EnqueuedCount - e0;
            m.CoverProbe = XWideRead(c0);
            XWideCount(m.CoverProbe, m.Fp, info.Width, info.Height);
            m.CoverPx = m.Cover?.Count(c => c.r > 127) ?? -1;
            MosaicWide.Enabled = false;
            try { m.Off = XForcedRender(app, info.Width, info.Height, aa, false); }
            finally { MosaicWide.Enabled = true; }
            m.LostNote = XJr6Lost(app, fix, m, aa);
        }
        return m;
    }

    /// <summary>Uncovered pixels of the footprint <paramref name="fp"/> dilated by 1.5 blocks of <paramref name="B"/> in a coverage picture
    /// (red over 127 = covered), each pixel counted once.</summary>
    static int XJr6Miss(bool[] fp, Color32[] cover, int w, int h, float B)
    {
        int ir = Mathf.CeilToInt(1.5f * B), miss = 0;
        float r2 = 1.5f * B * 1.5f * B;
        var seen = cover.Select(c => c.r > 127).ToArray();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!fp[y * w + x]) continue;
                for (int dy = -ir; dy <= ir; dy++)
                    for (int dx = -ir; dx <= ir; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h || dx * dx + dy * dy > r2) continue;
                        if (!seen[yy * w + xx]) { miss++; seen[yy * w + xx] = true; }
                    }
            }
        return miss;
    }

    /// <summary>Visible member pixels of a probe's masks (3D and surface added; -1: no copy read).</summary>
    static int XLostVisible(XWideProbe p) =>
        p == null || p.Copies <= 0 || (p.Visible < 0 && p.Visible3D < 0) ? -1 : Math.Max(0, p.Visible) + Math.Max(0, p.Visible3D);

    static string XLostText(string name, XWideProbe p, int miss)
    {
        if (p == null) return name + ": not read";
        int rec = p.Records[(int)MosaicWidePass.Record.Recorded];
        string layer = !p.LayersRead ? "no layer read" : p.LayerInFp >= 0 ? $"{p.LayerInFp} footprint px under layers >= Theta" : "layer read, not counted";
        return $"{name}: enqueued {p.Enq}, recorded {rec}, layer pass {(p.LayerPassEnqueued ? "enqueued" : "not enqueued")}, {layer}; visible {XLostVisible(p)} px " +
            $"(3D {p.Visible3D}, surface {p.Visible}), every-pixel {p.MembersAll} px ({p.MembersInFp} in the footprint), visible without the layer clip {p.MembersVisible} px; " +
            $"seed blocks {p.SeedBlocks} surface / {p.Seed3DBlocks} 3D; uncovered {miss} px";
    }

    /// <summary>A judged (b) moment whose visible member pixels (3D and surface, the capture's render) are under half its footprint, or whose
    /// reading already fails the (b) rule as far as the handler can tell (no wide group, the pass not enqueued in the capture, no coverage
    /// or wide-off picture, an uncovered footprint pixel), rendered again in the same frame after every other reading of the moment:
    /// XForcedRender with the wide pass's debug view, once as is ("again"), once with MosaicWideFeature.DiagnosticNoLayers ("without the
    /// layer pass"), once as is ("again 2"); each read from the pass's copies. The conclusion of a moment whose visible pixels are not under
    /// half its footprint: TRANSIENT when "again" enqueued the pass and left no footprint pixel uncovered, else UNDECIDED. Otherwise, F the
    /// footprint's pixels (normal moments read 1.09 to 1.38 F visible): TRANSIENT when "again" reads at least 0.9 F visible; else MASK GEOMETRY when "without the layer pass" reads
    /// every-pixel under 0.5 F or covering under 0.9 F of the footprint; else LAYER ROUTE when only "without the layer pass" reads at least
    /// 0.9 F ("again 2" under it) and "again" reads at least 0.9 F visible without the layer clip; else DEPTH ROUTE when "without the layer
    /// pass" reads under 0.9 F visible with its every-pixel normal and "again" reads under 0.9 F visible without the layer clip (either
    /// "again" count unread: that part is not required); else UNDECIDED. Every switch is put back; the clock does not move. Null when the moment is not lost.</summary>
    static string XJr6Lost(AppCore app, Jr6Fix fix, Jr6Moment m, string aa)
    {
        if (m.Fp == null || m.Fpn < Jr6LeastFootprint) return null;
        bool hasGroup = m.Groups != null && m.Groups.Count > 0;
        float B = hasGroup ? m.Groups[0].Block : 0f;
        int capMiss = hasGroup && m.Cover != null && m.Cover.Length == m.Fp.Length ? XJr6Miss(m.Fp, m.Cover, m.W, m.H, B) : -1;
        int vis = XLostVisible(m.CapProbe);
        bool maskLost = vis >= 0 && 2 * vis < m.Fpn;
        bool ruleFails = !hasGroup || m.CapEnq == 0 || m.Cover == null || m.Off == null || capMiss > 0;
        if (!maskLost && !ruleFails) return null;
        string state = XJr6StressState(app, fix);
        var names = new[] { "again", "without the layer pass", "again 2" };
        var probes = new XWideProbe[3];
        var misses = new int[3];
        int skips0 = MosaicWideFeature.DiagNoLayerSkips, skips = 0;
        bool noLayers0 = MosaicWideFeature.DiagnosticNoLayers, debug0 = MosaicWide.DebugView;
        try
        {
            for (int k = 0; k < 3; k++)
            {
                MosaicWideFeature.DiagnosticNoLayers = k == 1;
                MosaicWide.DebugView = true;
                var s0 = XWideSnap.Take();
                var pic = XForcedRender(app, m.W, m.H, aa, false);
                probes[k] = XWideRead(s0);
                XWideCount(probes[k], m.Fp, m.W, m.H);
                misses[k] = hasGroup && pic != null && pic.Length == m.Fp.Length ? XJr6Miss(m.Fp, pic, m.W, m.H, B) : -1;
                if (k == 1) skips = MosaicWideFeature.DiagNoLayerSkips - skips0;
            }
        }
        finally { MosaicWideFeature.DiagnosticNoLayers = noLayers0; MosaicWide.DebugView = debug0; }
        float F = m.Fpn;
        bool Recovers(XWideProbe p) => XLostVisible(p) >= 0.9f * F;
        var nl = probes[1];
        bool geomRead = nl != null && nl.MembersAll >= 0 && nl.MembersInFp >= 0;
        bool geomOk = geomRead && nl.MembersAll >= 0.5f * F && nl.MembersInFp >= 0.9f * F;
        // "again"'s own visible-without-the-clip count (the same render as its clipped mask): -1 not read
        int noClip = probes[0]?.MembersVisible ?? -1;
        bool layerByPass = Recovers(nl) && !Recovers(probes[2]);
        bool depthByPass = XLostVisible(nl) >= 0 && !Recovers(nl) && geomOk;
        string token =
            !maskLost ? (probes[0] != null && probes[0].Enq > 0 && misses[0] == 0 ? "TRANSIENT" : "UNDECIDED")
            : Recovers(probes[0]) ? "TRANSIENT"
            : geomRead && !geomOk ? "MASK GEOMETRY"
            : layerByPass && (noClip < 0 || noClip >= 0.9f * F) ? "LAYER ROUTE"
            : depthByPass && (noClip < 0 || noClip < 0.9f * F) ? "DEPTH ROUTE"
            : "UNDECIDED";
        string why = maskLost ? $"visible {vis} px < half of footprint {m.Fpn} px" : $"the (b) rule fails in the handler (group {hasGroup}, enqueued {m.CapEnq}, uncovered {capMiss} px)";
        var sb = new System.Text.StringBuilder();
        sb.Append($"LOST MOMENT {token} ({why}; F {m.Fpn} px, 0.9 F {0.9f * F:F0}); ");
        sb.Append(XLostText("the capture's render", m.CapProbe, capMiss));
        for (int k = 0; k < 3; k++) sb.Append("; ").Append(XLostText(names[k], probes[k], misses[k]));
        sb.Append($"; layer pass left out by the switch in {skips} render(s); state: {state}");
        var view = app.Runtime.GetPart<SceneViewCamera>()?.Camera;
        sb.Append("; ").Append(XJr6VpNote(m.CapProbe, view, m.W, m.H));
        return sb.ToString();
    }

    static bool XMarkerPx(Color32 c) => MosaicTest.Jr6IsMarker(new Color(CaptureService.SrgbToLinear(c.r), CaptureService.SrgbToLinear(c.g), CaptureService.SrgbToLinear(c.b), 1f));

    static void XJr6Judge(Jr6Moment m, Color32[] cap, bool wide, Jr6Tally t, int i)
    {
        if (m == null || cap == null || m.Fp == null || cap.Length != m.Fp.Length) { t.Missing++; t.Lines.Add($"m{i:00}: no picture or no reading"); return; }
        if (t.First == null) t.First = m.Centre;
        t.Moved = Mathf.Max(t.Moved, (m.Centre - t.First.Value).magnitude);
        string view = m.View >= 0 ? $"view {Jr6ViewNames[m.View]} (chosen by a footprint of {m.ChoiceFp} px)" : "view ?";
        if (m.Fpn < Jr6LeastFootprint) { t.NotJudged++; t.Lines.Add($"m{i:00}: {view}; footprint {m.Fpn} px, not judged"); return; }
        t.Judged++;
        t.LeastFp = Math.Min(t.LeastFp, m.Fpn);
        int w = m.W, h = m.H;
        if (!wide)
        {
            int mk = 0, ctrl = 0;
            for (int k = 0; k < cap.Length; k++)
                if (m.Fp[k])
                {
                    if (XMarkerPx(cap[k])) mk++;
                    if (m.Control != null && XMarkerPx(m.Control[k])) ctrl++;
                }
            t.Marks += mk;
            if (ctrl == 0) t.NoCtrl++;
            t.LeastCtrl = Math.Min(t.LeastCtrl, ctrl);
            if (!m.CaptureFrame || m.Drawn == 0) t.NoBlock++;
            t.Under += m.Under;
            if (m.Drawn > 0) t.LeastBlockRatio = Mathf.Min(t.LeastBlockRatio, m.LeastBlock / Mathf.Max(m.Floor, 1e-6f));
            t.Lines.Add($"m{i:00}: {view}; footprint {m.Fpn} px, markers {mk}, left out {ctrl}; F {m.Floor:F1}, least block {(m.Drawn > 0 ? m.LeastBlock : 0f):F1}, members {m.Drawn}, at {m.Centre.x:F2}, {m.Centre.y:F2}, {m.Centre.z:F2}");
            return;
        }
        // the capture's own enqueue count, where the path raises Starting (LastGroups alone keeps the last enqueued frame's groups,
        // which need not be the capture's)
        string diag = m.CapEnq < 0 ? "" : $"; wide pass enqueued {m.CapEnq} in the capture's render, {m.CoverEnq} in the coverage render ({m.CoverPx} px covered in the frame); {m.WideNote}";
        if (m.CapProbe != null || m.CoverProbe != null) diag += $"; the capture's renders: {XWideText(m.CapProbe)}; the coverage render: {XWideText(m.CoverProbe)}";
        if (m.LostNote != null) diag += "; " + m.LostNote;
        if (m.Groups == null || m.Groups.Count == 0 || m.CapEnq == 0 || m.Cover == null || m.Off == null) { t.NoGroup++; t.Lines.Add($"m{i:00}: {view}; footprint {m.Fpn} px, the wide pass did not run in the capture{diag}"); return; }
        var g = m.Groups[0];
        float B = g.Block;
        int miss = XJr6Miss(m.Fp, m.Cover, w, h, B);
        var sets = new Dictionary<long, HashSet<int>>();
        int changed = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int k = y * w + x;
                var a = cap[k];
                var o = m.Off[k];
                if (a.r == o.r && a.g == o.g && a.b == o.b) continue;
                changed++;
                long kx = (long)Mathf.Floor((x + 0.5f - g.Anchor.x) / B), ky = (long)Mathf.Floor((y + 0.5f - g.Anchor.y) / B);
                long key = kx * 1000000 + ky;
                if (!sets.TryGetValue(key, out var set)) sets[key] = set = new HashSet<int>();
                set.Add(a.r << 16 | a.g << 8 | a.b);
            }
        int mixed = sets.Values.Count(s => s.Count > 1);
        t.Uncovered += miss; t.Blocks += sets.Count; t.Mixed += mixed; t.LeastB = Mathf.Min(t.LeastB, B);
        if (m.CapEnq >= 0)
        {
            int outside = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (m.Fp[y * w + x] && !g.Bounds.Contains(new Vector2(x + 0.5f, y + 0.5f))) outside++;
            diag += $"; first group: anchor {g.Anchor.x:F0}, {g.Anchor.y:F0}, {outside} footprint px outside its rectangle";
        }
        t.Lines.Add($"m{i:00}: {view}; footprint {m.Fpn} px, block {B:F1} px, uncovered {miss} px, changed {changed} px, {sets.Count} blocks, {mixed} mixed, at {m.Centre.x:F2}, {m.Centre.y:F2}, {m.Centre.z:F2}{diag}");
    }

    static void XJr6Verdict(Jr6Fix fix, bool wide, string path, Jr6Tally t)
    {
        string what = $"JR6 {fix.Label} {(wide ? "(b)" : "(a)")} {path}";
        if (!wide)
        {
            Check($"{what}: 0 marker pixels in each moment's footprint, the marker shows there with the mosaic left out ({t.Judged} judged, {t.NotJudged} not judged, at least {Jr6LeastJudged})",
                t.Judged >= Jr6LeastJudged && t.Marks == 0 && t.NoCtrl == 0 && t.Missing == 0,
                $"{t.Marks} marker pixels, {t.NoCtrl} moments with no marker left out (least {(t.Judged > 0 ? t.LeastCtrl : 0)}), {t.Missing} missing, least footprint {(t.Judged > 0 ? t.LeastFp : 0)} px");
            Check($"{what}: every drawn member's block >= the capture's F at each judged moment", t.Judged > 0 && t.Under == 0 && t.NoBlock == 0,
                $"{t.Under} under, {t.NoBlock} moments without the capture's frame or a member, least block / F {(t.LeastBlockRatio < float.MaxValue ? t.LeastBlockRatio : 0):F2}");
        }
        else
            Check($"{what}: the coverage holds each moment's footprint dilated by 1.5 blocks, the changed pixels form flat blocks ({t.Judged} judged, {t.NotJudged} not judged, at least {Jr6LeastJudged})",
                t.Judged >= Jr6LeastJudged && t.Uncovered == 0 && t.Mixed == 0 && t.Blocks > 0 && t.NoGroup == 0 && t.Missing == 0,
                $"uncovered {t.Uncovered} px, {t.Blocks} blocks, {t.Mixed} mixed, {t.NoGroup} moments without the wide pass, {t.Missing} missing, least block {(t.LeastB < float.MaxValue ? t.LeastB : 0):F1} px");
        Check($"{what}: Present: the member moved at least {Jr6LeastMoved:F0} units over the walk", t.Moved >= Jr6LeastMoved, $"{t.Moved:F2} units");
        foreach (var l in t.Lines) Info(what + " " + l);
    }

    // ------------------------------------------------------------ JR6s (-jr6Stress <N>)

    const int Jr6StressProgress = 250, Jr6StressStopAfter = 5, Jr6StressRepeats = 3;
    /// <summary>The longest wait of one JR6s request (camera.set, capture, screenshot); a request that runs out ends the run.</summary>
    const double Jr6StressCallSec = 60;
    /// <summary>Seconds per JR6s moment added to the play-mode guard (ScriptTest.RunPlay).</summary>
    const double Jr6StressGuardSec = 2.0;

    /// <summary>-jr6Stress &lt;N&gt;: the moments of JR6s; 0 when the argument is absent or not a positive integer.</summary>
    static int Jr6StressMoments =>
        int.TryParse(Arg("-jr6Stress"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n) && n > 0 ? n : 0;

    /// <summary>-jr6Route capture | screenshot | alternate (capture on even moments, screenshot on odd ones); capture when absent.</summary>
    static string Jr6StressRoute => Arg("-jr6Route") ?? "capture";

    static string XV3(Vector3 v) => $"({v.x:F4}, {v.y:F4}, {v.z:F4})";

    /// <summary>The play report so far, under the header RunPlay writes at its start (End writes the full report over it).</summary>
    static void XStressFlush()
    {
        try { File.WriteAllText(PlayReport, "SUMMARY: 0 PASS, 1 FAIL\nScriptTest.play: started, no result yet (JR6s: the report so far)\n" + rep, new System.Text.UTF8Encoding(false)); }
        catch (Exception e) { Debug.LogWarning("JR6s: the report so far was not written: " + e.Message); }
    }

    /// <summary>The subject's state, read in a capture's Rendered handler before the reading's own renders: the frame and clock, the body's
    /// animation (row, layer-0 state, normalized time, speed), each mosaic member's renderer bounds centre, the hips and the view camera.</summary>
    static string XJr6StressState(AppCore app, Jr6Fix fix)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append($"frame {Time.frameCount}, time {Time.time:F4}, delta {Time.deltaTime:F4}");
        var an = HS2Next.Motion.Animation.CharaAnimation.Of(fix.Ctx.Root);
        if (an != null && an.IsLoaded)
        {
            var st = an.StateInfo;
            sb.Append($"; animation {(an.Current != null ? an.Current.Key.ToString() : "none")}, state {st.fullPathHash}, normalized {st.normalizedTime:F5}, length {st.length:F4} s, speed {an.Speed:F2}");
        }
        else sb.Append("; animation not loaded");
        var members = MosaicSet.StateOf(fix.Ctx)?.Members;
        if (members != null)
            foreach (var mm in members)
                sb.Append(mm.Renderer ? $"; member {mm.Renderer.name} bounds centre {XV3(mm.Renderer.bounds.center)}" : "; member (no renderer)");
        sb.Append($"; hips {(fix.Hips ? XV3(fix.Hips.position) : "none")}");
        var cam = app.Runtime.GetPart<SceneViewCamera>()?.Camera;
        if (cam)
        {
            var q = cam.transform.rotation;
            sb.Append($"; view camera {XV3(cam.transform.position)}, euler {XV3(cam.transform.eulerAngles)}, rotation ({q.x:F6}, {q.y:F6}, {q.z:F6}, {q.w:F6}), fov {cam.fieldOfView:F2}");
        }
        return sb.ToString();
    }

    /// <summary>One JR6s moment through XJr6Judge into a tally of its own; failing as XJr6Verdict's (b) condition on this moment alone (missing,
    /// the wide pass not run in the capture, uncovered pixels, mixed blocks, or judged with no changed block); not judged under the least footprint.</summary>
    static (bool fail, bool judged, string line) XJr6StressJudge(Dictionary<string, Jr6Moment> moments, Jr6Shot shot, int i)
    {
        moments.TryGetValue(shot.File ?? "", out var m);
        var t = new Jr6Tally();
        XJr6Judge(m, shot.Pic, true, t, i);
        bool fail = t.Missing > 0 || t.NoGroup > 0 || t.Uncovered > 0 || t.Mixed > 0 || (t.Judged > 0 && t.Blocks == 0);
        return (fail, t.Judged > 0, t.Lines.Count > 0 ? t.Lines[0] : "no line");
    }

    static IEnumerator XJr6Stress(AppCore app)
    {
        bool wide0 = MosaicWide.Enabled;
        try { yield return XJr6StressRun(app); }
        finally
        {
            xArmed = null;
            xStarting = null;
            xJr6Enq0 = -1;
            xJr6Snap = null;
            MosaicWidePass.DiagnosticCopy = false;
            MosaicWide.Enabled = wide0;
            MosaicWide.DebugView = false;
        }
        yield return PCall(app, new { cmd = "scene.new" });
        yield return PFrames(3);
        MosaicTest.Jr6Cleanup();
        xJr6Cam = null;
        XVpCamDrop();
    }

    static IEnumerator XJr6StressRun(AppCore app)
    {
        int n = Jr6StressMoments;
        string route = Jr6StressRoute;
        if (!Check("JR6s: -jr6Route is capture, screenshot or alternate", route == "capture" || route == "screenshot" || route == "alternate", route)) yield break;
        bool mover = app.Bridge.Server.Commands.Contains("obj.moveTo");
        var box = new Jr6Fix[1];
        yield return XJr6Fixture(app, "BR-Chan", femaleRel, "female", box);
        var fix = box[0];
        if (fix == null) yield break;
        MosaicWide.Enabled = true;
        MosaicTest.Jr6UseComposite(fix.Ctx, fix.Gradient);
        yield return PCall(app, new { cmd = "obj.transform", key = fix.Key, pos = new[] { -Jr6Walk / 2f, 0f, Jr6Line }, rot = new[] { 0f, 90f, 0f }, undo = false });
        yield return PFrames(3);
        if (mover)
        {
            yield return PCall(app, new { cmd = "obj.moveTo", key = fix.Key, target = new[] { Jr6Walk / 2f, 0f, Jr6Line }, stop = 0f, time = Jr6Seconds });
            if (!Check("JR6s: obj.moveTo to the walk's end", POk, Short(pLastText))) yield break;
            var arrived = new bool[1];
            yield return PlayModeHarness.WaitUntil(() => (app.Runtime.GetPart<ScriptedMoves>()?.Count ?? 0) == 0, 60, arrived);
            if (!Check("JR6s: the move ended within 60 s", arrived[0], "")) yield break;
        }
        else
        {
            yield return PCall(app, XJr6Step(fix, 1f));
            if (!Check("JR6s: obj.transform to the walk's end", POk, Short(pLastText))) yield break;
        }
        yield return PFrames(3);
        Info($"JR6s: {(mover ? "obj.moveTo" : "obj.transform")} to {Jr6Walk / 2f:F1}, 0, {Jr6Line:F1}; member centre {XV3(fix.Centre)}, hips {XV3(fix.Hips.position)}; {n} moments, route {route}, {Jr6W} x {Jr6H}, frame {Time.frameCount}");

        var moments = new Dictionary<string, Jr6Moment>(StringComparer.OrdinalIgnoreCase);
        var chosen = (view: -1, fp: 0);
        string state = null;
        xHandlerErrors.Clear();
        xJr6Enq0 = -1;
        xJr6Snap = null;
        MosaicWidePass.DiagnosticCopy = true;
        xStarting = XJr6Starting(true);
        var read = XJr6Reader(app, fix, true, moments, () => chosen);
        xArmed = info => { state = XJr6StressState(app, fix); read(info); };
        int done = 0, failing = 0, judged = 0, notJudged = 0, errors = 0, frame0 = Time.frameCount;
        bool stuck = false;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < n && failing < Jr6StressStopAfter; i++)
        {
            string path = route == "alternate" ? (i % 2 == 0 ? "capture" : "screenshot") : route;
            moments.Clear();
            state = null;
            var shot = new Jr6Shot();
            yield return XJr6Shot(app, fix, path, true, c => chosen = c, shot, Jr6StressCallSec);
            var (fail, isJudged, line) = XJr6StressJudge(moments, shot, i);
            if (shot.Pic == null) line += "; reply " + Short(shot.Reply);
            string firstState = state;
            done++;
            if (shot.TimedOut)
            {
                failing++;
                stuck = true;
                Info($"JR6s FAIL moment {i} ({path}): a request ran out of {Jr6StressCallSec:F0} s; the run stops: {line}");
                Info($"JR6s moment {i} state: {firstState ?? "not read (no Rendered)"}");
                Debug.Log($"JR6s: moment {i}: a request ran out of time, the run stops");
                XStressFlush();
                break;
            }
            if (xHandlerErrors.Count > 0)
            {
                fail = true;
                errors++;
                line += "; handler errors: " + string.Join("; ", xHandlerErrors.Take(3));
                xHandlerErrors.Clear();
            }
            if (fail)
            {
                failing++;
                Info($"JR6s FAIL moment {i} ({path}): {line}");
                Info($"JR6s moment {i} state: {firstState ?? "not read (no Rendered)"}; view {(shot.View >= 0 ? Jr6ViewNames[shot.View] : "?")} chosen by a footprint of {shot.Fp} px; aim {JsonConvert.SerializeObject(shot.Aim)}");
                for (int r = 1; r <= Jr6StressRepeats; r++)
                {
                    moments.Clear();
                    state = null;
                    var again = new Jr6Shot { View = shot.View, Fp = shot.Fp, Aim = shot.Aim };
                    yield return XJr6Shot(app, fix, path, false, c => chosen = c, again, Jr6StressCallSec);
                    var (fail2, _, line2) = XJr6StressJudge(moments, again, i);
                    if (again.Pic == null) line2 += "; reply " + Short(again.Reply);
                    if (xHandlerErrors.Count > 0) { fail2 = true; line2 += "; handler errors: " + string.Join("; ", xHandlerErrors.Take(3)); xHandlerErrors.Clear(); }
                    if (again.TimedOut) { fail2 = true; stuck = true; line2 += $"; the request ran out of {Jr6StressCallSec:F0} s, the run stops"; }
                    Info($"JR6s moment {i} repeat {r} ({path}, same view, no camera.set): {(fail2 ? "FAILS" : "passes")}: {line2}; state: {state ?? "not read (no Rendered)"}");
                    if (stuck) break;
                }
                if (stuck) { XStressFlush(); break; }
                Debug.Log($"JR6s: moment {i} fails ({failing} failing of {done})");
                XStressFlush();
            }
            else if (isJudged) judged++;
            else notJudged++;
            if (done % Jr6StressProgress == 0)
            {
                string p = $"JR6 stress progress: {done} of {n} moments, {failing} failing, {judged} judged, {notJudged} not judged, {sw.Elapsed.TotalSeconds:F0} s ({1000.0 * sw.Elapsed.TotalSeconds / done:F0} ms and {(Time.frameCount - frame0) / (double)done:F1} frames per moment)";
                Info(p);
                Debug.Log(p);
                XStressFlush();
            }
            yield return PFrames(2);
        }
        string end = $"JR6 stress: {done} moments, {failing} failing";
        Info(end);
        Debug.Log(end);
        Check($"JR6s: 0 failing moments of {n} ({route})", failing == 0 && !stuck && judged > 0 && done == n,
            $"{done} run, {failing} failing (the run stops at {Jr6StressStopAfter}){(stuck ? $", stopped by a request that ran out of {Jr6StressCallSec:F0} s" : "")}, {judged} judged, {notJudged} not judged, {errors} with handler errors, {sw.Elapsed.TotalSeconds:F0} s ({(done > 0 ? 1000.0 * sw.Elapsed.TotalSeconds / done : 0):F0} ms and {(done > 0 ? (Time.frameCount - frame0) / (double)done : 0):F1} frames per moment)");
    }

    // ------------------------------------------------------------ the z row of the mask's view-projection (XJr6Lost, JR6r)

    static Camera xVpCam;

    static void XVpCamDrop()
    {
        if (xVpCam) Object.DestroyImmediate(xVpCam.gameObject);
        xVpCam = null;
    }

    /// <summary>The view matrix and projection of a capture's camera of <paramref name="view"/> at <paramref name="w"/> x <paramref name="h"/>
    /// (CaptureService.RenderFrameCore: a root camera at the view's position and rotation with its field of view and clip planes,
    /// ResetProjectionMatrix, aspect w / h), read from a hidden camera set up the same way.</summary>
    static (Matrix4x4 v, Matrix4x4 p) XCaptureMatrices(Camera view, int w, int h)
    {
        if (!xVpCam)
        {
            var go = new GameObject("hs2next_jr6_vp_camera") { hideFlags = HideFlags.HideAndDontSave };
            xVpCam = go.AddComponent<Camera>();
            xVpCam.enabled = false;
        }
        xVpCam.transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
        xVpCam.fieldOfView = view.fieldOfView;
        xVpCam.nearClipPlane = view.nearClipPlane;
        xVpCam.farClipPlane = view.farClipPlane;
        xVpCam.ResetProjectionMatrix();
        xVpCam.aspect = w / (float)h;
        return (xVpCam.worldToCameraMatrix, xVpCam.projectionMatrix);
    }

    /// <summary>a0 b0 + a1 b1 + a2 b2 + a3 b3 in that order with every product and partial sum rounded to float.</summary>
    static float XSeq(float a0, float b0, float a1, float b1, float a2, float b2, float a3, float b3)
    {
        float s = (float)(a0 * b0);
        s = (float)(s + (float)(a1 * b1));
        s = (float)(s + (float)(a2 * b2));
        return (float)(s + (float)(a3 * b3));
    }

    /// <summary>The same sum of the double products, rounded to float once at the end.</summary>
    static float XOnce(float a0, float b0, float a1, float b1, float a2, float b2, float a3, float b3) =>
        (float)((double)a0 * b0 + (double)a1 * b1 + (double)a2 * b2 + (double)a3 * b3);

    /// <summary>Element m23 of GL.GetGPUProjectionMatrix(p, true) * v three ways: the managed Matrix4x4 product (as MosaicWidePass forms
    /// LastManagedViewProj), XSeq and XOnce of row 2 of the GPU projection and column 3 of v.</summary>
    static (float managed, float seq, float once) XVpM23(Matrix4x4 v, Matrix4x4 p)
    {
        var g = GL.GetGPUProjectionMatrix(p, true);
        return ((g * v).m23, XSeq(g.m20, v.m03, g.m21, v.m13, g.m22, v.m23, g.m23, v.m33), XOnce(g.m20, v.m03, g.m21, v.m13, g.m22, v.m23, g.m23, v.m33));
    }

    /// <summary>Where a vertex lands in the depth test with the managed m23 against the float-sequential m23: "equal", "farther" or "nearer"
    /// (with a reversed z buffer the smaller clip z is farther).</summary>
    static string XVpClass(float managed, float seq) =>
        managed == seq ? "equal" : (SystemInfo.usesReversedZBuffer ? managed < seq : managed > seq) ? "farther" : "nearer";

    static string XBits(float f) => BitConverter.SingleToInt32Bits(f).ToString("X8", System.Globalization.CultureInfo.InvariantCulture);

    static bool XSameBits(Matrix4x4 a, Matrix4x4 b)
    {
        for (int i = 0; i < 16; i++) if (BitConverter.SingleToInt32Bits(a[i]) != BitConverter.SingleToInt32Bits(b[i])) return false;
        return true;
    }

    /// <summary>The z row of a capture render's view-projection: from the pass's matrices of the probe's renders (when read) and from
    /// XCaptureMatrices of the view camera now, m23 managed (bits and value), float-sequential and rounded once (bits) and the class; whether
    /// the two sources agree bit for bit; the view camera's position, rotation, field of view and clip planes as float bits.</summary>
    static string XJr6VpNote(XWideProbe p, Camera view, int w, int h)
    {
        string Row(Matrix4x4 v, Matrix4x4 pr)
        {
            var (mg, sq, on) = XVpM23(v, pr);
            return $"m23 managed {XBits(mg)} ({mg.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}), float-sequential {XBits(sq)}, rounded once {XBits(on)}: managed {XVpClass(mg, sq)}";
        }
        var sb = new System.Text.StringBuilder("matrix: ");
        if (p != null && p.HasMatrices) sb.Append("the pass's last recording ").Append(Row(p.PassView, p.PassProjection)).Append($", its managed product's m23 {XBits(p.PassManaged.m23)}");
        else sb.Append("the pass's matrices not read");
        if (view)
        {
            var (v, pr) = XCaptureMatrices(view, w, h);
            sb.Append("; a capture camera of the view now ").Append(Row(v, pr));
            if (p != null && p.HasMatrices) sb.Append(XSameBits(v, p.PassView) && XSameBits(pr, p.PassProjection) ? " (view and projection equal to the pass's bit for bit)" : " (view or projection differs from the pass's)");
            var tr = view.transform;
            var pos = tr.position;
            var q = tr.rotation;
            sb.Append($"; view camera bits: position {XBits(pos.x)} {XBits(pos.y)} {XBits(pos.z)}, rotation {XBits(q.x)} {XBits(q.y)} {XBits(q.z)} {XBits(q.w)}, fov {XBits(view.fieldOfView)}, near {XBits(view.nearClipPlane)}, far {XBits(view.farClipPlane)}");
        }
        return sb.ToString();
    }

    // ------------------------------------------------------------ JR6r (-jr6Replay <N>)

    const int Jr6ReplayProgress = 250, Jr6ReplayBlock = 24, Jr6ReplayTries = 40000, Jr6ReplayPoses = 4000, Jr6ReplayMoveEvery = 3, Jr6ReplayShown = 10;
    const float Jr6ReplayStep = 4e-6f;
    /// <summary>Seconds per JR6r sample added to the play-mode guard (ScriptTest.RunPlay).</summary>
    const double Jr6ReplayGuardSec = 3.0;
    // jr6_026 m13 (HERO107, record, view "70 -y") as its line prints them: the view camera, the hips, dance_00's normalized time
    static readonly Vector3 Jr6E3Camera = new Vector3(2.1182f, 14.0969f, 17.2745f), Jr6E3Euler = new Vector3(18.9327f, 181.1507f, 0f), Jr6E3Hips = new Vector3(0.8820f, 11.0129f, 1.9642f);
    const float Jr6E3Time = 5.80485f, Jr6E3Fov = 23f;

    /// <summary>-jr6Replay &lt;N&gt;: the samples of JR6r; 0 when the argument is absent or not a positive integer.</summary>
    static int Jr6ReplaySamples =>
        int.TryParse(Arg("-jr6Replay"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n) && n > 0 ? n : 0;

    /// <summary>-jr6ReplaySubject hero | br | both; both when absent.</summary>
    static string Jr6ReplaySubject => Arg("-jr6ReplaySubject") ?? "both";

    static readonly string[] Jr6ReplayKinds = { "natural", "farther (product)", "farther (managed control)", "nearer (product)" };

    sealed class Jr6ReplayTally
    {
        public int Done, Lost, Unread, NaturalFarther, NaturalNearer, NoFar, NoNear, Shown;
        /// <summary>Farther product renders whose recorded pass matrices equal XCaptureMatrices of the moved view bit for bit, and the others.</summary>
        public int FarSame, FarDiffer;
        /// <summary>Per kind (Jr6ReplayKinds): renders, judged renders, lost renders.</summary>
        public readonly int[] Renders = new int[4], Judged = new int[4], LostOf = new int[4];
        public float FarMoved;
        public readonly List<string> Lines = new List<string>();
    }

    /// <summary>(1) of JR6r: over <paramref name="n"/> camera poses near jr6_026 m13's view (position within 3 units on each axis, pitch and
    /// yaw within 20 degrees), m23 of a hidden camera's Camera.cullingMatrix and of the managed product projectionMatrix * worldToCameraMatrix
    /// against XSeq and XOnce, counted over the poses where those two differ; and the classes of XVpM23 over the same poses.</summary>
    static string XJr6NativeProduct(int n)
    {
        var rnd = new System.Random(20261116);
        int differ = 0, natSeq = 0, natOnce = 0, natOther = 0, manSeq = 0, manOnce = 0, manOther = 0, far = 0, near = 0;
        var go = new GameObject("hs2next_jr6_np_camera") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            for (int i = 0; i < n; i++)
            {
                var pos = Jr6E3Camera + new Vector3((float)(rnd.NextDouble() * 6 - 3), (float)(rnd.NextDouble() * 6 - 3), (float)(rnd.NextDouble() * 6 - 3));
                var rot = Quaternion.Euler(Jr6E3Euler + new Vector3((float)(rnd.NextDouble() * 40 - 20), (float)(rnd.NextDouble() * 40 - 20), 0f));
                cam.transform.SetPositionAndRotation(pos, rot);
                cam.fieldOfView = Jr6E3Fov;
                cam.nearClipPlane = SceneViewCamera.NearClip;
                cam.farClipPlane = SceneViewCamera.FarClip;
                cam.ResetProjectionMatrix();
                cam.aspect = Jr6W / (float)Jr6H;
                cam.ResetCullingMatrix();
                Matrix4x4 v = cam.worldToCameraMatrix, p = cam.projectionMatrix, c = cam.cullingMatrix;
                float sq = XSeq(p.m20, v.m03, p.m21, v.m13, p.m22, v.m23, p.m23, v.m33), on = XOnce(p.m20, v.m03, p.m21, v.m13, p.m22, v.m23, p.m23, v.m33);
                float mg = (p * v).m23;
                if (sq != on)
                {
                    differ++;
                    if (c.m23 == sq) natSeq++; else if (c.m23 == on) natOnce++; else natOther++;
                    if (mg == sq) manSeq++; else if (mg == on) manOnce++; else manOther++;
                }
                var (gm, gs, _) = XVpM23(v, p);
                string k = XVpClass(gm, gs);
                if (k == "farther") far++;
                else if (k == "nearer") near++;
            }
        }
        finally { Object.DestroyImmediate(go); }
        return $"{n} poses; m23 of projectionMatrix * worldToCameraMatrix where the float-sequential sum and the sum rounded once differ ({differ} poses): " +
            $"native Camera.cullingMatrix = float-sequential {natSeq}, = rounded once {natOnce}, neither {natOther}; managed Matrix4x4 product = float-sequential {manSeq}, = rounded once {manOnce}, neither {manOther}; " +
            $"m23 of GL.GetGPUProjectionMatrix(P, true) * V, managed against float-sequential: farther {far}, nearer {near}, equal {n - far - near} (reversed z {SystemInfo.usesReversedZBuffer})";
    }

    /// <summary>One render through CaptureService.RenderSync of the view now (Jr6W x Jr6H, aa none, no frame) with
    /// MosaicWidePass.DiagnosticManagedMatrix as <paramref name="managed"/>: its visible member pixels (XLostVisible; -1 not read) and the probe.</summary>
    static (int vis, XWideProbe p) XJr6ReplayRender(AppCore app, Camera view, bool[] fp, bool managed)
    {
        var s0 = XWideSnap.Take();
        MosaicWidePass.DiagnosticManagedMatrix = managed;
        try { CaptureService.RenderSync(app.Runtime, view, new CaptureRequest { Width = Jr6W, Height = Jr6H, Aa = CaptureService.None, Frame = false, MaxPixels = CaptureLimits.HardMaxPixels }); }
        finally { MosaicWidePass.DiagnosticManagedMatrix = false; }
        var p = XWideRead(s0);
        XWideCount(p, fp, Jr6W, Jr6H);
        return (XLostVisible(p), p);
    }

    /// <summary>The members' footprint (JR6's, eroded 1 px) with the view now.</summary>
    static bool[] XJr6ReplayFootprint(Camera view, Jr6Fix fix)
    {
        if (!xJr6Cam) xJr6Cam = MosaicTest.Jr6Camera();
        xJr6Cam.transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
        xJr6Cam.fieldOfView = view.fieldOfView;
        xJr6Cam.nearClipPlane = view.nearClipPlane;
        xJr6Cam.farClipPlane = view.farClipPlane;
        bool[] fp = null;
        XForced(() => fp = MosaicTest.Jr6Footprint(xJr6Cam, Jr6W, Jr6H, fix.Ctx));
        return fp;
    }

    /// <summary>A render of kind <paramref name="kind"/> into the tally; true when it is judged (footprint at least Jr6LeastFootprint) and
    /// lost (visible under half the footprint) or unread. Product renders count into Lost and Unread.</summary>
    static bool XJr6ReplayJudge(Jr6ReplayTally t, int kind, int vis, int fpn)
    {
        bool product = kind != 2;
        t.Renders[kind]++;
        if (fpn < Jr6LeastFootprint) return false;
        t.Judged[kind]++;
        if (vis < 0) { if (product) t.Unread++; return true; }
        if (2 * vis >= fpn) return false;
        t.LostOf[kind]++;
        if (product) t.Lost++;
        return true;
    }

    /// <summary>The renders of one JR6r sample at the view camera's pose now: the footprint and the render of that pose; then the camera
    /// moved along its own axis in steps of Jr6ReplayStep (at most Jr6ReplayTries) to the first pose whose XVpM23 class is "farther" and the
    /// first whose class is "nearer" (XCaptureMatrices of the moved view); the farther pose rendered as the product and with
    /// MosaicWidePass.DiagnosticManagedMatrix, the nearer pose as the product; the view put back. A lost or unread product render adds a
    /// line with the state and XJr6VpNote. Returns a summary of the sample's renders.</summary>
    static string XJr6ReplayPoses(AppCore app, Jr6Fix fix, Camera view, string label, Jr6ReplayTally t)
    {
        var pos0 = view.transform.position;
        var rot = view.transform.rotation;
        var axis = rot * Vector3.forward;
        var fp = XJr6ReplayFootprint(view, fix);
        int fpn = fp.Count(b => b);
        var (v0, p0) = XCaptureMatrices(view, Jr6W, Jr6H);
        var (mg0, sq0, _) = XVpM23(v0, p0);
        string cls0 = XVpClass(mg0, sq0);
        if (cls0 == "farther") t.NaturalFarther++;
        else if (cls0 == "nearer") t.NaturalNearer++;
        string state = null;
        void Note(int kind, int vis, XWideProbe p, float moved)
        {
            state ??= XJr6StressState(app, fix);
            t.Lines.Add($"JR6r {(vis < 0 ? "UNREAD" : "LOST")} {label}: {Jr6ReplayKinds[kind]}, camera moved {moved.ToString("E2", System.Globalization.CultureInfo.InvariantCulture)} along its axis; " +
                $"visible {vis} px of footprint {fpn} px (3D {p?.Visible3D ?? -1}, surface {p?.Visible ?? -1}), every-pixel {p?.MembersAll ?? -1} px ({p?.MembersInFp ?? -1} in the footprint), " +
                $"visible without the layer clip {p?.MembersVisible ?? -1} px; state: {state}; {XJr6VpNote(p, view, Jr6W, Jr6H)}");
        }
        var r0 = XJr6ReplayRender(app, view, fp, false);
        if (XJr6ReplayJudge(t, 0, r0.vis, fpn)) Note(0, r0.vis, r0.p, 0f);
        string sum = $"footprint {fpn} px; natural ({cls0}) visible {r0.vis} px";
        float farAt = float.NaN, nearAt = float.NaN;
        for (int j = 1; j <= Jr6ReplayTries && (float.IsNaN(farAt) || float.IsNaN(nearAt)); j++)
        {
            float d = j * Jr6ReplayStep;
            view.transform.SetPositionAndRotation(pos0 + axis * d, rot);
            var (v, p) = XCaptureMatrices(view, Jr6W, Jr6H);
            var (mg, sq, _) = XVpM23(v, p);
            string k = XVpClass(mg, sq);
            if (k == "farther" && float.IsNaN(farAt)) farAt = d;
            else if (k == "nearer" && float.IsNaN(nearAt)) nearAt = d;
        }
        if (float.IsNaN(farAt)) { t.NoFar++; sum += $"; no farther pose in {Jr6ReplayTries} steps"; }
        else
        {
            view.transform.SetPositionAndRotation(pos0 + axis * farAt, rot);
            t.FarMoved = Mathf.Max(t.FarMoved, farAt);
            var rf = XJr6ReplayRender(app, view, fp, false);
            var (vf, pf) = XCaptureMatrices(view, Jr6W, Jr6H);
            if (rf.p != null && rf.p.HasMatrices && XSameBits(vf, rf.p.PassView) && XSameBits(pf, rf.p.PassProjection)) t.FarSame++;
            else t.FarDiffer++;
            if (XJr6ReplayJudge(t, 1, rf.vis, fpn)) Note(1, rf.vis, rf.p, farAt);
            var rc = XJr6ReplayRender(app, view, fp, true);
            XJr6ReplayJudge(t, 2, rc.vis, fpn);
            sum += $"; farther at {farAt.ToString("E2", System.Globalization.CultureInfo.InvariantCulture)}: product visible {rf.vis} px, managed control visible {rc.vis} px (every-pixel {rc.p?.MembersAll ?? -1} px)";
        }
        if (float.IsNaN(nearAt)) { t.NoNear++; sum += $"; no nearer pose in {Jr6ReplayTries} steps"; }
        else
        {
            view.transform.SetPositionAndRotation(pos0 + axis * nearAt, rot);
            var rn = XJr6ReplayRender(app, view, fp, false);
            if (XJr6ReplayJudge(t, 3, rn.vis, fpn)) Note(3, rn.vis, rn.p, nearAt);
            sum += $"; nearer at {nearAt.ToString("E2", System.Globalization.CultureInfo.InvariantCulture)}: product visible {rn.vis} px";
        }
        view.transform.SetPositionAndRotation(pos0, rot);
        return sum;
    }

    static void XJr6ReplayFlush(Jr6ReplayTally t)
    {
        if (t.Lines.Count == 0) return;
        foreach (var l in t.Lines) Info(l);
        t.Lines.Clear();
        XStressFlush();
    }

    static IEnumerator XJr6Replay(AppCore app)
    {
        bool wide0 = MosaicWide.Enabled;
        try { yield return XJr6ReplayRun(app); }
        finally
        {
            xArmed = null;
            xStarting = null;
            MosaicWidePass.DiagnosticCopy = false;
            MosaicWidePass.DiagnosticManagedMatrix = false;
            MosaicWide.Enabled = wide0;
            MosaicWide.DebugView = false;
            XVpCamDrop();
        }
        yield return PCall(app, new { cmd = "scene.new" });
        yield return PFrames(3);
        MosaicTest.Jr6Cleanup();
        xJr6Cam = null;
    }

    static IEnumerator XJr6ReplayRun(AppCore app)
    {
        int n = Jr6ReplaySamples;
        string subj = Jr6ReplaySubject;
        if (!Check("JR6r: -jr6ReplaySubject is hero, br or both", subj == "hero" || subj == "br" || subj == "both", subj)) yield break;
        var view = app.Runtime.GetPart<SceneViewCamera>()?.Camera;
        if (!Check("JR6r: the view camera exists", view != null, "")) yield break;
        string np = XJr6NativeProduct(Jr6ReplayPoses);
        Info("JR6r (1) " + np);
        Debug.Log("JR6r (1) " + np);
        bool mover = app.Bridge.Server.Commands.Contains("obj.moveTo");
        var males = subj == "both" ? new[] { true, false } : new[] { subj == "hero" };
        var t = new Jr6ReplayTally();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int frame0 = Time.frameCount;
        for (int si = 0; si < males.Length; si++)
        {
            bool male = males[si];
            int share = n / males.Length + (si < n % males.Length ? 1 : 0);
            var box = new Jr6Fix[1];
            yield return XJr6Fixture(app, male ? "HERO107" : "BR-Chan", male ? maleRel : femaleRel, male ? "male" : "female", box);
            var fix = box[0];
            if (fix == null) continue;
            var an = HS2Next.Motion.Animation.CharaAnimation.Of(fix.Ctx.Root);
            try
            {
                if (!Check($"JR6r {fix.Label}: dance_00 is loaded", an != null && an.IsLoaded, "")) continue;
                MosaicWide.Enabled = true;
                if (!fix.Male) MosaicTest.Jr6UseComposite(fix.Ctx, fix.Gradient);
                MosaicWidePass.DiagnosticCopy = true;
                if (male)
                {
                    // (2) jr6_026 m13: the time set and pinned, the root moved along x until the hips' x is the log's
                    yield return PCall(app, new { cmd = "obj.transform", key = fix.Key, pos = new[] { Jr6E3Hips.x, 0f, Jr6Line }, rot = new[] { 0f, 90f, 0f }, undo = false });
                    an.NormalizedTime = Jr6E3Time;
                    an.PinTime(Jr6E3Time);
                    yield return PFrames(3);
                    float rootX = Jr6E3Hips.x + (Jr6E3Hips.x - fix.Hips.position.x);
                    yield return PCall(app, new { cmd = "obj.transform", key = fix.Key, pos = new[] { rootX, 0f, Jr6Line }, rot = new[] { 0f, 90f, 0f }, undo = false });
                    yield return PFrames(3);
                    view.fieldOfView = Jr6E3Fov;
                    view.transform.SetPositionAndRotation(Jr6E3Camera, Quaternion.Euler(Jr6E3Euler));
                    string e3state = XJr6StressState(app, fix);
                    string e3 = XJr6ReplayPoses(app, fix, view, "jr6_026 m13", t);
                    Info($"JR6r (2) jr6_026 m13 on HERO107: root x {rootX:F4}; member centre {XV3(fix.Centre)} (the log's at 1.90, 8.92, 2.10); state: {e3state}; {e3}; {XJr6VpNote(null, view, Jr6W, Jr6H)}");
                    XJr6ReplayFlush(t);
                }
                // (3) the samples: blocks of Jr6ReplayBlock, still (even blocks) and moving (odd blocks)
                int nStill = 0;
                for (int i = 0; i < share; i++) if ((i / Jr6ReplayBlock) % 2 == 0) nStill++;
                int sIdx = 0;
                float moveFrom = 0f, moveTo = 0f;
                for (int i = 0; i < share; i++)
                {
                    bool still = (i / Jr6ReplayBlock) % 2 == 0;
                    string label;
                    if (still)
                    {
                        if (i % Jr6ReplayBlock == 0 && i > 0)
                        {
                            var arrived = new bool[1];
                            yield return PlayModeHarness.WaitUntil(() => (app.Runtime.GetPart<ScriptedMoves>()?.Count ?? 0) == 0, 60, arrived);
                        }
                        float x = -Jr6Walk / 2f + Jr6Walk * Mathf.Repeat(0.618034f * sIdx, 1f);
                        float time = 5f + (sIdx + 0.5f) / Mathf.Max(1, nStill);
                        yield return PCall(app, new { cmd = "obj.transform", key = fix.Key, pos = new[] { x, 0f, Jr6Line }, rot = new[] { 0f, 90f, 0f }, undo = false });
                        an.NormalizedTime = time;
                        an.PinTime(time);
                        yield return PFrames(2);
                        sIdx++;
                        label = $"{fix.Label} sample {i} still (x {x:F4}, time {time:F5}, view {Jr6ViewNames[i % 9]})";
                    }
                    else
                    {
                        if (i % Jr6ReplayBlock == 0)
                        {
                            an.UnpinTime();
                            moveFrom = fix.Ctx.Root.transform.position.x;
                            moveTo = moveFrom > 0f ? -Jr6Walk / 2f : Jr6Walk / 2f;
                            if (mover) yield return PCall(app, new { cmd = "obj.moveTo", key = fix.Key, target = new[] { moveTo, 0f, Jr6Line }, stop = 0f, time = Jr6Moments * Jr6RecordEvery / 30f });
                        }
                        if (mover) yield return PFrames(Jr6ReplayMoveEvery);
                        else
                        {
                            float u = (i % Jr6ReplayBlock + 1) / (float)Jr6ReplayBlock;
                            yield return PCall(app, new { cmd = "obj.transform", key = fix.Key, pos = new[] { moveFrom + (moveTo - moveFrom) * u, 0f, Jr6Line }, undo = false });
                            yield return PFrames(1);
                        }
                        int moves = app.Runtime.GetPart<ScriptedMoves>()?.Count ?? 0;
                        label = $"{fix.Label} sample {i} moving (root x {fix.Ctx.Root.transform.position.x:F4}, {moves} scripted move(s) active, view {Jr6ViewNames[i % 9]})";
                    }
                    view.fieldOfView = Jr6E3Fov;
                    var dir = XJr6Views(fix.Normal)[i % 9];
                    view.transform.SetPositionAndRotation(fix.Centre + dir * Jr6View, XJr6Look(dir));
                    int far0 = t.Judged[2];
                    string sum = XJr6ReplayPoses(app, fix, view, label, t);
                    if (t.Judged[2] > far0 && t.Shown < Jr6ReplayShown) { t.Shown++; Info($"JR6r {label}: {sum}"); }
                    t.Done++;
                    XJr6ReplayFlush(t);
                    if (t.Done % Jr6ReplayProgress == 0)
                    {
                        double sec = sw.Elapsed.TotalSeconds;
                        string pl = $"JR6r progress: {t.Done} of {n} samples, {t.Lost} lost and {t.Unread} unread product renders; natural poses farther {t.NaturalFarther}, nearer {t.NaturalNearer}; " +
                            $"managed control lost at {t.LostOf[2]} of {t.Judged[2]} judged farther poses; {sec:F0} s ({60.0 * t.Done / Math.Max(1.0, sec):F1} samples per minute, {(Time.frameCount - frame0) / (double)t.Done:F1} frames per sample)";
                        Info(pl);
                        Debug.Log(pl);
                        XStressFlush();
                    }
                }
            }
            finally
            {
                if (an != null) an.UnpinTime();
                foreach (var (m, tex) in fix.Saved) if (m) m.SetTexture("_MainTex", tex);
            }
        }
        double total = sw.Elapsed.TotalSeconds;
        string kinds = string.Join("; ", Enumerable.Range(0, 4).Select(k => $"{Jr6ReplayKinds[k]}: {t.Renders[k]} renders, {t.Judged[k]} judged, {t.LostOf[k]} lost"));
        Info($"JR6r: {kinds}; natural poses farther {t.NaturalFarther}, nearer {t.NaturalNearer} of {t.Done}; no farther pose within {Jr6ReplayTries} steps {t.NoFar}, no nearer {t.NoNear}; the farthest move {t.FarMoved.ToString("E2", System.Globalization.CultureInfo.InvariantCulture)} units");
        int cj = t.Judged[2], cl = t.LostOf[2];
        string verdict = cj == 0 ? "UNDECIDED (no judged farther pose)"
            : t.FarSame == 0 ? "UNDECIDED (no farther product render recorded the hidden camera's view and projection)"
            : cl >= 0.9 * cj ? (t.Lost == 0 && t.Unread == 0 ? "MANAGED PRODUCT LOSES, PRODUCT PATH HOLDS" : "MANAGED PRODUCT LOSES, PRODUCT PATH ALSO LOSES")
            : cl == 0 ? "MANAGED PRODUCT HOLDS AT ITS FARTHER POSES"
            : "MIXED";
        string vl = $"JR6r verdict: {verdict} (managed control lost at {cl} of {cj} judged farther poses; product renders lost {t.Lost}, unread {t.Unread}; the pass's view and projection equal to the hidden camera's bit for bit at {t.FarSame} of {t.FarSame + t.FarDiffer} farther product renders)";
        Info(vl);
        Debug.Log(vl);
        int productJudged = t.Judged[0] + t.Judged[1] + t.Judged[3];
        Check($"JR6r: 0 lost or unread product renders over {n} samples ({subj})", t.Lost == 0 && t.Unread == 0 && productJudged > 0 && t.Done == n,
            $"{t.Done} run, {productJudged} product renders judged, {t.Lost} lost, {t.Unread} unread; managed control lost at {cl} of {cj}; {total:F0} s ({60.0 * t.Done / Math.Max(1.0, total):F1} samples per minute)");
    }

    // ============================================================ YT1-YT4: thumbnails under the skin scope (Phase 6.10)

    const int YtMoments = 24, YtFrontFloor = 20000, YtStepFloor = 30000, YtLeastPresent = 3;
    const float YtDt = 1f / 30f, YtLeastMotion = 1f;
    const string YtThumbCamera = "hs2next_thumbnail_camera";

    static IEnumerator Play_S_Thumbs()
    {
        if (!WantAny("YT1", "YT2", "YT3", "YT4")) yield break;
        current = "S_Thumbs";
        if (!Check("S: a graphics device", SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, SystemInfo.graphicsDeviceType.ToString())) yield break;
        yield return PStartApp();
        var app = AppCore.Current;
        if (!Check("S: the app runs with its bridge and runtime", app != null && app.Stage == AppStage.Ready && app.Bridge != null && app.Runtime != null && app.Runtime.Ops.ThumbnailRenderer != null, app?.StageName ?? "none")) yield break;
        var inner = app.Runtime.Ops.ThumbnailRenderer;
        RenderPipelineManager.beginCameraRendering += SYtOnBegin;
        try
        {
            if (POpen("YT1", "a thumbnail of a moving character equals a render with forced recalculation (stepped scene, command's point, Front, View)")) yield return SYt1(app);
            if (POpen("YT2", "each renderer's own flag comes back after a thumbnail")) yield return SYt2(app);
            if (POpen("YT4", "a still scene's thumbnails as before; the Front framing sees the character")) yield return SYt4(app);
            if (POpen("YT3", "the mosaic rule on a moving member through the scene thumbnail")) yield return SYt3(app);
        }
        finally
        {
            RenderPipelineManager.beginCameraRendering -= SYtOnBegin;
            sYtArmed = false;
            CaptureService.RecalculateSkin = true;
            if (app.Runtime != null && app.Runtime.Ops.ThumbnailRenderer != inner) app.Runtime.Ops.ThumbnailRenderer = inner;
            MosaicWide.DebugView = false;
        }
        yield return PStopApp();
    }

    // ------------------------------------------------------------ the thumbnail paths in memory

    /// <summary><paramref name="f"/> with CaptureService.RecalculateSkin false (the test hook: the scope does nothing), the flag put back.</summary>
    static T SHookOff<T>(Func<T> f)
    {
        bool was = CaptureService.RecalculateSkin;
        CaptureService.RecalculateSkin = false;
        try { return f(); }
        finally { CaptureService.RecalculateSkin = was; }
    }

    /// <summary><paramref name="f"/> with forceMatrixRecalculationPerRender on every enabled skinned renderer (each flag put back).</summary>
    static T SForced<T>(Func<T> f)
    {
        T r = default;
        XForced(() => r = f());
        return r;
    }

    /// <summary>The scene thumbnail as the app renders it (SceneOps.ThumbnailRenderer), decoded in memory.</summary>
    static Color32[] SScene(AppCore app) => XDecode(app.Runtime.Ops.ThumbnailRenderer());

    /// <summary>A character's card thumbnail as a save renders it (StudioOps.RenderCharaThumbnail), its pixels; the texture destroyed.</summary>
    static Color32[] SCard(AppCore app, string key, CharaThumbnailFraming framing)
    {
        var r = app.Ops.RenderCharaThumbnail(key, framing);
        var t = (r.Value as CharaThumbnailRender)?.Texture;
        if (!t) return null;
        try { return t.GetPixels32(); }
        finally { Object.Destroy(t); }
    }

    static Vector3 SHand(AppCore app, string key)
    {
        var ctx = app.Runtime.Charas().FirstOrDefault(c => c.NodeId == key)?.Context;
        return ctx?.BodyBones != null && ctx.BodyBones.TryGetValue("cf_J_Hand_R", out var t) && t ? t.position : Vector3.zero;
    }

    sealed class SYtMoment
    {
        public int Frame, App = -1, AppMost, Ctrl = -1, CtrlMost;
        public Vector3 Hand;
        /// <summary>The stepped path: the step was taken (SceneRuntime.Step steps a paused clock only) and the right hand's travel over it.</summary>
        public bool Stepped;
        public float Travel;
    }

    /// <summary>One moment of a path in this engine frame: the app's render, its hook-off control and the forced reference.</summary>
    static SYtMoment SYt1Moment(AppCore app, string key, string path)
    {
        var m = new SYtMoment { Frame = Time.frameCount };
        Func<Color32[]> shot = path == "front" ? () => SCard(app, key, CharaThumbnailFraming.Front)
                             : path == "view" ? () => SCard(app, key, CharaThumbnailFraming.View)
                             : (Func<Color32[]>)(() => SScene(app));
        SHookOff(() => SScene(app));   // the frame's draw
        if (path == "stepped")
        {
            var h0 = SHand(app, key);
            m.Stepped = app.Runtime.Step(1, YtDt);
            m.Travel = (SHand(app, key) - h0).magnitude;
        }
        var ctrl = SHookOff(shot);
        var got = shot();
        var reference = SForced(shot);
        m.App = XDiff(got, reference, out m.AppMost);
        m.Ctrl = XDiff(ctrl, reference, out m.CtrlMost);
        m.Hand = SHand(app, key);
        return m;
    }

    /// <summary>BR-Chan dancing on a new scene's own view (no camera.set; Step 0's thumbstep): the stepped path's fixture.</summary>
    static IEnumerator SYtDancerOwnView(AppCore app, string[] key)
    {
        key[0] = null;
        yield return PCall(app, new { cmd = "scene.new" });
        yield return PCall(app, new { cmd = "chara.load", path = femaleRel, sex = "female" });
        string k = Key(pLast);
        if (!Check("YT1 stepped: BR-Chan loads", POk && k != null, Short(pLastText))) yield break;
        yield return PCall(app, new { cmd = "chara.anime", key = k, group = 11, category = 5, no = 0, speed = 1f, loop = true });
        if (!Check("YT1 stepped: dance_00 plays", POk, Short(pLastText))) yield break;
        yield return PFrames(23);
        key[0] = k;
    }

    static IEnumerator SYt1(AppCore app)
    {
        var key = new string[1];
        xHandlerErrors.Clear();
        string saved = null;
        foreach (var path in new[] { "stepped", "command", "front", "view" })
        {
            // the stepped path on a new scene's own view, the others on JR1's view of the whole figure (the lead's ruling after 20261109-0013)
            if (path == "stepped") yield return SYtDancerOwnView(app, key);
            else if (path == "command") yield return XDancer(app, key);
            if (key[0] == null) yield break;
            var ms = new List<SYtMoment>();
            var inner = app.Runtime.Ops.ThumbnailRenderer;
            if (path == "stepped")
            {
                // a step steps a paused clock only: the dance advances by each moment's step (the lead's ruling after 20261108-2349)
                yield return PCall(app, new { cmd = "scene.pause", paused = true });
                if (!Check("YT1 stepped: the scene clock paused for the steps", POk, Short(pLastText))) continue;
                yield return PFrames(3);
            }
            for (int i = 0; i < YtMoments; i++)
            {
                if (path == "command")
                {
                    // the scene thumbnail at a command's point: the save's own render, read in place
                    SYtMoment cur = null;
                    app.Runtime.Ops.ThumbnailRenderer = () =>
                    {
                        var png = inner();
                        try
                        {
                            var c = new SYtMoment { Frame = Time.frameCount };
                            var got = XDecode(png);
                            var ctrl = SHookOff(() => XDecode(inner()));
                            var reference = SForced(() => XDecode(inner()));
                            c.App = XDiff(got, reference, out c.AppMost);
                            c.Ctrl = XDiff(ctrl, reference, out c.CtrlMost);
                            c.Hand = SHand(app, key[0]);
                            cur = c;
                        }
                        catch (Exception e) { xHandlerErrors.Add(e.GetType().Name + ": " + e.Message); }
                        return png;
                    };
                    try { yield return PCall(app, new { cmd = "scene.save", name = "s_yt1", overwrite = true, thumb = "render" }); }
                    finally { app.Runtime.Ops.ThumbnailRenderer = inner; }
                    if (POk && (string)pLast?["thumbnail"] == "render") saved = (string)pLast["path"];
                    else Info("YT1 command: scene.save " + Short(pLastText));
                    ms.Add(cur);
                }
                else ms.Add(SYt1Moment(app, key[0], path));
                yield return PFrames(5);
            }
            if (path == "stepped") yield return PCall(app, new { cmd = "scene.pause", paused = false });
            bool stepPath = path == "stepped";
            int bad = ms.Count(m => m == null || m.App != 0 || (stepPath && !m.Stepped));
            var lines = ms.Select((m, i) => m == null ? $"m{i:00}: no reading" : $"m{i:00} frame {m.Frame}: thumbnail {m.App} px (most {m.AppMost}), hook off {m.Ctrl} px (most {m.CtrlMost})" +
                (stepPath ? (m.Stepped ? $", the step taken, the right hand moved {m.Travel:F4} units over it" : ", the step refused (missing)") : "")).ToList();
            Check($"YT1 {path}: each thumbnail equals the forced render of its moment (0 px over {XLevels} levels; {ms.Count(m => m != null && (!stepPath || m.Stepped))} of {YtMoments} moments{(stepPath ? ", each after its step" : "")})",
                ms.Count == YtMoments && bad == 0, $"{bad} differ or missing; " + string.Join("; ", lines.Take(6)));
            var read = ms.Where(m => m != null).ToList();
            if (path == "stepped" || path == "front")
            {
                int floor = path == "stepped" ? YtStepFloor : YtFrontFloor;
                int over = read.Count(m => m.Ctrl >= floor);
                Check($"YT1 {path}: Present: the hook-off control differs from the forced render on at least {floor:N0} px at {YtLeastPresent} moments or more", over >= YtLeastPresent,
                    $"{over} of {read.Count}; least {(read.Count > 0 ? read.Min(m => m.Ctrl) : 0):N0}, most {(read.Count > 0 ? read.Max(m => m.Ctrl) : 0):N0} px");
            }
            else
            {
                float moved = read.Count > 1 ? read.Max(m => (m.Hand - read[0].Hand).magnitude) : 0f;
                Check($"YT1 {path}: Present: the right hand moved at least {YtLeastMotion:F0} unit between the moments", moved >= YtLeastMotion,
                    $"{moved:F2} units; hook off {string.Join(", ", read.Select(m => m.Ctrl))} px");
            }
            foreach (var l in lines) Info($"YT1 {path} {l}");
            Measure($"YT1 {path}: thumbnail {string.Join("/", read.Select(m => m.App))} px; hook off {string.Join("/", read.Select(m => m.Ctrl))} px");
        }
        if (saved != null && File.Exists(saved)) File.Delete(saved);
        if (xHandlerErrors.Count > 0) Check("YT1: the control and reference renders ran", false, string.Join("; ", xHandlerErrors.Take(3)));
        Info("YT1: skinned renderers switched on by the last thumbnail's scope: " + CaptureService.LastSkinScopeCount);
    }

    // ------------------------------------------------------------ YT2

    static IEnumerator SYt2(AppCore app)
    {
        var key = new string[1];
        yield return XDancer(app, key);
        if (key[0] == null) yield break;
        var smrs = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(s => s && s.enabled).ToArray();
        if (!Check("YT2: enabled skinned renderers in the scene", smrs.Length > 1, smrs.Length + "")) yield break;
        var chosen = smrs.FirstOrDefault(s => !s.forceMatrixRecalculationPerRender) ?? smrs[0];
        bool chosenWas = chosen.forceMatrixRecalculationPerRender;
        chosen.forceMatrixRecalculationPerRender = true;
        try
        {
            var before = smrs.Select(s => s.forceMatrixRecalculationPerRender).ToArray();
            int off = before.Count(b => !b);
            foreach (var (what, run) in new (string, Func<Color32[]>)[]
            {
                ("scene thumbnail", () => SScene(app)),
                ("Front card thumbnail", () => SCard(app, key[0], CharaThumbnailFraming.Front)),
                ("View card thumbnail", () => SCard(app, key[0], CharaThumbnailFraming.View)),
            })
            {
                var px = run();
                var after = smrs.Select(s => s && s.forceMatrixRecalculationPerRender).ToArray();
                int changed = Enumerable.Range(0, smrs.Length).Count(i => after[i] != before[i]);
                Check($"YT2 {what}: every renderer's flag equals its flag before ({smrs.Length} renderers, {off} off, {smrs.Length - off} on)", px != null && changed == 0, $"{changed} changed");
                Check($"YT2 {what}: Present: the renderer that had it on keeps it ({chosen.name})", chosen && chosen.forceMatrixRecalculationPerRender, "");
                // the Front framing's default pose may release option items (their renderers) before the scope opens: its count is printed
                if (what.StartsWith("Front", StringComparison.Ordinal))
                    Info($"YT2 {what}: the scope switched on {CaptureService.LastSkinScopeCount} renderers ({off} enabled renderers had it off before the default pose)");
                else
                    Check($"YT2 {what}: the scope switched on every enabled renderer that had it off", CaptureService.LastSkinScopeCount == off, $"{CaptureService.LastSkinScopeCount} switched, {off} off before");
                yield return PFrames(2);
            }
        }
        finally { if (chosen) chosen.forceMatrixRecalculationPerRender = chosenWas; }
    }

    // ------------------------------------------------------------ YT4

    static IEnumerator SYt4(AppCore app)
    {
        var key = new string[1];
        yield return XDancer(app, key);
        if (key[0] == null) yield break;
        yield return PCall(app, new { cmd = "scene.pause", paused = true });
        if (!Check("YT4: the scene paused", POk, Short(pLastText))) yield break;
        yield return PFrames(10);
        var real = app.Runtime.FindChara(key[0]);
        var view = app.Runtime.GetPart<SceneViewCamera>()?.Camera;
        if (!Check("YT4: BR-Chan built and the view camera", real != null && view, "")) yield break;
        var h0 = SHand(app, key[0]);
        // one engine frame: the frame's draw, then each path with the test hook off and with the scope
        SHookOff(() => SScene(app));
        var sceneOff = SHookOff(() => app.Runtime.Ops.ThumbnailRenderer());
        var sceneOn = app.Runtime.Ops.ThumbnailRenderer();
        var viewOff = SHookOff(() => CharaThumbnail.CaptureView(real, view, app.Ops.ThumbnailRenderSettings));
        var viewOn = CharaThumbnail.CaptureView(real, view, app.Ops.ThumbnailRenderSettings);
        SHookOff(() => SScene(app));
        var frontOff = SHookOff(() => SCard(app, key[0], CharaThumbnailFraming.Front));
        var frontOn = SCard(app, key[0], CharaThumbnailFraming.Front);
        int sceneDiff = XDiff(XDecode(sceneOff), XDecode(sceneOn), out _), viewDiff = XDiff(XDecode(viewOff), XDecode(viewOn), out _);
        int front = XDiff(frontOff, frontOn, out int frontMost);
        Check("YT4: the scene thumbnail of a paused scene: the same bytes with the scope and with the test hook off", sceneOn != null && sceneOff != null && sceneOn.SequenceEqual(sceneOff),
            $"{sceneOn?.Length ?? 0} / {sceneOff?.Length ?? 0} bytes, {sceneDiff} px over {XLevels} levels");
        Check("YT4: the View card thumbnail of the paused BR-Chan: the same bytes with the scope and with the test hook off", viewOn != null && viewOff != null && viewOn.SequenceEqual(viewOff),
            $"{viewOn?.Length ?? 0} / {viewOff?.Length ?? 0} bytes, {viewDiff} px over {XLevels} levels");
        Check($"YT4: Present: the Front card thumbnail of the same paused character differs on at least {YtFrontFloor:N0} px", front >= YtFrontFloor, $"{front:N0} px (most {frontMost})");
        Check("YT4: the character stood still (the right hand within 1e-4 units)", (SHand(app, key[0]) - h0).magnitude <= 1e-4f, $"{(SHand(app, key[0]) - h0).magnitude:G3}");
        Measure($"YT4: scene {sceneDiff} px, View {viewDiff} px, Front {front:N0} px (scope against hook off, paused)");
        yield return PCall(app, new { cmd = "scene.pause", paused = false });
    }

    // ------------------------------------------------------------ YT3

    /// <summary>The thumbnail camera's mosaic step read at its begin (the last of its renders wins); armed by YT3.</summary>
    static bool sYtArmed, sYtSeen;
    static float sYtFloor, sYtLeast;
    static int sYtDrawn, sYtUnder;

    static void SYtOnBegin(ScriptableRenderContext c, Camera cam)
    {
        if (!sYtArmed || !cam || cam.name != YtThumbCamera) return;
        var f = MosaicCamera.FrameOf(cam);
        if (f == null) return;
        sYtSeen = true;
        sYtFloor = f.FloorPx;
        sYtDrawn = 0; sYtUnder = 0; sYtLeast = float.MaxValue;
        foreach (var g in f.Groups)
            foreach (var mm in g.Members)
            {
                sYtDrawn++;
                if (mm.BlockPx < f.FloorPx) sYtUnder++;
                sYtLeast = Mathf.Min(sYtLeast, mm.BlockPx);
            }
    }

    static IEnumerator SYt3(AppCore app)
    {
        bool wide0 = MosaicWide.Enabled;
        bool mover = app.Bridge.Server.Commands.Contains("obj.moveTo");
        int w = HS2Next.Save.ThumbnailCapture.Width, h = HS2Next.Save.ThumbnailCapture.Height;
        Info($"YT3: the walk {(mover ? "by obj.moveTo" : "by obj.transform steps")}, {Jr6Walk} units in {Jr6Seconds} s, dance_00 playing; {YtMoments} moments a walk through the scene thumbnail, {w} x {h}");
        try
        {
            foreach (var (label, rel, sex) in new[] { ("BR-Chan", femaleRel, "female"), ("HERO107", maleRel, "male") })
            {
                var box = new Jr6Fix[1];
                yield return XJr6Fixture(app, label, rel, sex, box);
                var fix = box[0];
                if (fix == null) continue;
                foreach (bool wide in new[] { false, true })
                {
                    MosaicWide.Enabled = wide;
                    if (!fix.Male) MosaicTest.Jr6UseComposite(fix.Ctx, wide ? fix.Gradient : fix.Marker);
                    var t = new Jr6Tally();
                    yield return SYt3Walk(app, fix, wide, mover, w, h, t);
                }
                foreach (var (m, tex) in fix.Saved) if (m) m.SetTexture("_MainTex", tex);
            }
        }
        finally
        {
            MosaicWide.Enabled = wide0;
            MosaicWide.DebugView = false;
            sYtArmed = false;
        }
        yield return PCall(app, new { cmd = "scene.new" });
        yield return PFrames(3);
        MosaicTest.Jr6Cleanup();
        xJr6Cam = null;
        XVpCamDrop();
    }

    static IEnumerator SYt3Walk(AppCore app, Jr6Fix fix, bool wide, bool mover, int w, int h, Jr6Tally t)
    {
        string what = $"YT3 {fix.Label} {(wide ? "(b)" : "(a)")} scene thumbnail";
        yield return PCall(app, new { cmd = "obj.transform", key = fix.Key, pos = new[] { -Jr6Walk / 2f, 0f, Jr6Line }, rot = new[] { 0f, 90f, 0f }, undo = false });
        yield return PFrames(3);
        var moments = new List<(Jr6Moment m, Color32[] px)>();
        xHandlerErrors.Clear();
        if (mover) yield return PCall(app, new { cmd = "obj.moveTo", key = fix.Key, target = new[] { Jr6Walk / 2f, 0f, Jr6Line }, stop = 0f, time = Jr6Seconds });
        for (int i = 0; i < YtMoments; i++)
        {
            if (!mover) yield return PCall(app, XJr6Step(fix, (i + 1) / (float)YtMoments));
            var pick = XJr6Choose(app, fix, w, h);   // in the frame before the thumbnail, by the footprint alone
            yield return PCall(app, pick.aim);
            // the moment, in this engine frame: the scene thumbnail, then its readings
            Jr6Moment m = null;
            Color32[] px = null;
            try
            {
                sYtArmed = true; sYtSeen = false;
                var groups = new List<MosaicWideGroup>();
                try
                {
                    px = SScene(app);
                    if (wide) groups.AddRange(MosaicWideFeature.LastGroups);
                }
                finally { sYtArmed = false; }
                var view = app.Runtime.GetPart<SceneViewCamera>().Camera;
                m = new Jr6Moment { Path = "thumb" + i, Centre = fix.Centre, W = w, H = h, CaptureFrame = sYtSeen, Floor = sYtFloor, Drawn = sYtDrawn, Under = sYtUnder, LeastBlock = sYtLeast, View = pick.view, ChoiceFp = pick.fp };
                if (wide) m.Groups = groups;
                if (!xJr6Cam) xJr6Cam = MosaicTest.Jr6Camera();
                xJr6Cam.transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
                xJr6Cam.fieldOfView = view.fieldOfView;
                xJr6Cam.nearClipPlane = view.nearClipPlane;
                xJr6Cam.farClipPlane = view.farClipPlane;
                XForced(() => m.Fp = MosaicTest.Jr6Footprint(xJr6Cam, w, h, fix.Ctx));
                m.Fpn = m.Fp.Count(x => x);
                if (!wide) MosaicTest.Jr6WithoutMosaic(fix.Ctx, fix.Marker, () => m.Control = SForced(() => SScene(app)));
                else
                {
                    MosaicWide.DebugView = true;
                    try { m.Cover = SForced(() => SScene(app)); }
                    finally { MosaicWide.DebugView = false; }
                    MosaicWide.Enabled = false;
                    try { m.Off = SForced(() => SScene(app)); }
                    finally { MosaicWide.Enabled = true; }
                }
            }
            catch (Exception e) { xHandlerErrors.Add(e.GetType().Name + ": " + e.Message); }
            moments.Add((m, px));
            yield return PFrames(2);
        }
        // the footprints first: with fewer than 20 moments over 150 px nothing is judged
        int over = moments.Count(x => x.m != null && x.m.Fpn >= Jr6LeastFootprint);
        string fps = string.Join(", ", moments.Select(x => x.m?.Fpn ?? -1));
        if (!Check($"{what}: Present: at least {Jr6LeastJudged} moments with a footprint of {Jr6LeastFootprint} px or more (else nothing is judged)", over >= Jr6LeastJudged, $"{over} of {moments.Count}; footprints {fps}"))
            yield break;
        for (int i = 0; i < moments.Count; i++) XJr6Judge(moments[i].m, moments[i].px, wide, t, i);
        if (!wide)
        {
            Check($"{what}: 0 marker pixels in each moment's footprint, the marker shows there with the mosaic left out ({t.Judged} judged, {t.NotJudged} not judged, at least {Jr6LeastJudged})",
                t.Judged >= Jr6LeastJudged && t.Marks == 0 && t.NoCtrl == 0 && t.Missing == 0,
                $"{t.Marks} marker pixels, {t.NoCtrl} moments with no marker left out (least {(t.Judged > 0 ? t.LeastCtrl : 0)}), {t.Missing} missing, least footprint {(t.Judged > 0 ? t.LeastFp : 0)} px");
            Check($"{what}: every drawn member's block >= the thumbnail's F at each judged moment", t.Judged > 0 && t.Under == 0 && t.NoBlock == 0,
                $"{t.Under} under, {t.NoBlock} moments without the thumbnail camera's step or a member, least block / F {(t.LeastBlockRatio < float.MaxValue ? t.LeastBlockRatio : 0):F2}");
        }
        else
            Check($"{what}: the coverage holds each moment's footprint dilated by 1.5 blocks, the changed pixels form flat blocks ({t.Judged} judged, {t.NotJudged} not judged, at least {Jr6LeastJudged})",
                t.Judged >= Jr6LeastJudged && t.Uncovered == 0 && t.Mixed == 0 && t.Blocks > 0 && t.NoGroup == 0 && t.Missing == 0,
                $"uncovered {t.Uncovered} px, {t.Blocks} blocks, {t.Mixed} mixed, {t.NoGroup} moments without the wide pass, {t.Missing} missing, least block {(t.LeastB < float.MaxValue ? t.LeastB : 0):F1} px");
        Check($"{what}: Present: the member moved at least {Jr6LeastMoved:F0} units over the walk", t.Moved >= Jr6LeastMoved, $"{t.Moved:F2} units");
        if (xHandlerErrors.Count > 0) Check($"{what}: the moments' renders ran", false, string.Join("; ", xHandlerErrors.Take(3)));
        foreach (var l in t.Lines) Info(what + " " + l);
    }
}

/// <summary>MosaicTest's fixture of the moving-member rows (WV3m, RV3), reached by ScriptTest's JR6 (Phase 6.9); MosaicTest's own groups do not use these.</summary>
public static partial class MosaicTest
{
    internal static void Jr6HideClothes(CharaContext ctx) => HideClothes(ctx);
    internal static MosaicMember Jr6Member(CharaContext ctx, string name) => Member(ctx, name);
    internal static Texture2D Jr6MarkerComposite(CharaContext ctx) => Composite(ctx, 2048, 6, Cells(3), Skin);
    internal static Texture2D Jr6GradientComposite(CharaContext ctx) => Composite(ctx, 2048, 0, Gradient(2048), Skin);
    internal static Texture2D Jr6Checker() => Wv3mChecker(2048, 5);
    internal static void Jr6UseComposite(CharaContext ctx, Texture t) => UseComposite(ctx, t);
    internal static void Jr6WithoutMosaic(CharaContext ctx, Texture t, Action a) => WithoutMosaic(ctx, t, a);
    internal static Camera Jr6Camera() => NewCam(false, UnityEngine.Rendering.Universal.AntialiasingMode.None);
    internal static bool[] Jr6Footprint(Camera cam, int w, int h, CharaContext ctx) => Erode(Footprint(cam, w, h, ctx), w, h, 1);
    internal static bool Jr6IsMarker(Color c) => IsMarker(c);
    internal static MosaicWideFeature Jr6WideFeature() => WideFeature();
    internal static void Jr6Cleanup() => Cleanup();
}
