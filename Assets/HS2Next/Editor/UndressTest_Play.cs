// UndressTest.play (Phase 7.3 package U, 17.1, 17.2): the drape tool's modes Slide, Tear, Cut and Grab and the Drape panel's
// section «Undress, tear, grab» in Editor play with the app and the UI (port 17960), on BR-Chan of Tools/targets.json added by the UI's op with the app's defaults
// (physics and the look on, her animation as loaded, standing still by the measured stillness of 7.2 trial 2); input through ui.input, the panel through its widgets
// and ui.state; judged by the cloth part, the blocks, the history and the panel's lines. Every group starts from scene.new and inherits nothing. A pose or drape that
// exposes the body is judged by numbers only: nothing is captured or written. Groups (the one-second rule: each control's visible change at its default):
//   OP1   «Slide» mode: a 1 s drag along the body from the bottom's waist moves its ring >= 0.2 units along its path by the release; one entry «Slide»
//   OP2   (with OD6's UI side) the waist row's «Down 5 cm»: the ring >= 0.4 along its path and the entry «Slide» within 1 s; 0.5 +- 0.05 after the rest (ON11); «Up 5 cm» back
//   OP3   (with OP4 and OC2's UI side) «Take off» of the bottom: within 1 s the waist moved >= 0.2 and the line reads «Taking off… n %» with «Cancel» live; by 6 s
//         one entry «Take off», the slot off, an item lying on the floor; «Put back on»: the garment drawn again at the next frame, the drape as before bit for bit,
//         the item kept
//   OP3T  «Take off» of the top (15 s, the lead's OW11 bar for its part)
//   OP5   «Loosen» to 10 cm and released: «Cloth» then «Drape» (the garment let fall at once); the bottom's particles move p50 >= 0.1 within 1.5 s
//   OP6   «Tears when pulled» on: the line names the limit at once; a default «Drag» pulled 1 unit out of the top tears it (>= 1 split), its sides >= 0.03 apart
//   OP7   (with OP8 and OP9) «Tear» mode, a 1 s stroke across the top: a slit, sides >= 0.03 apart; «Cut» mode: a line across the bottom (sides >= 0.03 apart) and
//         a click on the top (a hole of radius >= 0.1); «Mend the last tear», «Mend all tears»: one operation fewer, then the garment whole, at the next frame
//   OP10  (with OP11 and OP12) «Grab» mode: the top's hem dragged to her right hand and released there: held at the hand (its centre within 0.1 of the hand's
//         skin), the line names the hand; an IK drag of that hand by 1 unit with the panel closed: the hem starts to follow within 1.5 s and is within 0.15 of the
//         hand's skin within 4 s; «Release» in the grab list: the grab leaves the list and the overlay at once
// The bars above were set before the first run (the package's notes). -only OP1+OP2 picks groups; -report <path> keeps a run apart.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.Api.Unity;
using HS2Next.App;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI;
using HS2Next.UI.Core;
using HS2Next.UI.Gizmos;
using HS2Next.UI.Panels;
using HS2Next.UI.Viewport;
using HS2Next.UI.Widgets;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

public static partial class UndressTest
{
    /// <summary>The play row's port.</summary>
    public const int PlayPort = 17960;
    static string PlayReport => Arg("-report") ?? Path.Combine(OutDir, "undress_play_report.txt");
    const string PlayUserData = "Spike/out/undress/play_userdata";
    static string PlayLaunch =>
        "{\"app\":{\"autoStart\":true},\"ui\":{\"enabled\":true,\"language\":\"en\"},\"userData\":\"" + PlayUserData + "\",\"bridge\":{\"port\":" + (Arg("-port") ?? PlayPort.ToString()) +
        ",\"outputDir\":\"Spike/out/undress/play_out\",\"allowQuit\":false}}";

    /// <summary>The panel's 5 cm (StudioOps.UndressSlideStep), printed beside a slide's Moved.</summary>
    const float DrapeCallsSlideStep = StudioOps.UndressSlideStep;

    // the bars (spec 12; the lead's OW11 bars by part)
    const double PlSecond = 1.0, PlLoosenSeconds = 1.5, PlFollowStart = 1.5, PlFollowEnd = 4.0, PlBottomOff = 6.0, PlTopOff = 15.0;

    public static void RunPlay()
    {
        Directory.CreateDirectory(OutDir);
        File.WriteAllText(PlayReport, "SUMMARY: 0 PASS, 1 FAIL\nUndressTest.play: started, no result yet\n", new UTF8Encoding(false));
        PlayModeHarness.Start("UndressTest.PlayMain", PlayReport, 40, true, PlayLaunch);
    }

    static IEnumerator PlayMain()
    {
        Begin();
        CpuMinute.Ensure();   // (7.3a) the minute before OPQ1's click (its entry line is judged only when that minute's CPU is under 15 %)
        var sw = Stopwatch.StartNew();
        rep.AppendLine($"UndressTest.play (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}, screen {Screen.width}x{Screen.height}); {Load()}");
        rep.AppendLine($"Burst: BurstCompiler.IsEnabled {Unity.Burst.BurstCompiler.IsEnabled}; ClothPart.BurstEnabled {ClothPart.BurstEnabled}");
        try { LoadTargets(); }
        catch (Exception e) { current = "play"; Check("targets", false, e.ToString()); }
        var parts = Parts("Play_", typeof(IEnumerator));
        Info("parts: " + string.Join(", ", parts.Select(p => p.Name.Substring("Play_".Length))));
        foreach (var p in parts)
        {
            current = p.Name;
            IEnumerator body = null;
            try { body = (IEnumerator)p.Invoke(null, null); }
            catch (Exception e) { Check("part " + p.Name + " started", false, (e.InnerException ?? e).ToString()); }
            if (body != null) yield return PlSafe(body);
        }
        if (PlTools != null && PlTools.Running) PlTools.End(PlTools.Current);
        End(PlayReport, sw, "UndressTest.RunPlay (play mode)");
        Debug.Log($"UNDRESS PLAY TEST DONE: {passes} PASS, {fails} FAIL");
        PlayModeHarness.ExitCode = fails > 0 ? 1 : 0;
    }

    // ------------------------------------------------------------ the app, the UI, input

    static AppCore PlApp => AppCore.Current;
    static UiHost PlHost => UiHost.Current;
    static UiContext PlUi => PlHost?.Context;
    static ToolHost PlTools => PlUi?.Tools;
    static ViewportHost PlVp => PlUi.Viewport;
    static IPanel PlPanel => PlHost?.Root?.panel;
    static SceneRuntime PlRt => PlApp.Runtime;
    static ClothPart PlPart => PlRt.GetPart<ClothPart>();
    static DrapePanel PlP => DrapePanel.Current;
    static DrapeUndressSection PlSec => PlP?.Undress;
    static DrapeTool PlTool => PlTools?.Current as DrapeTool;
    static int PlUndos => PlUi.Session.Commands.UndoList.Count;
    static string PlTop => PlUi.Session.Commands.UndoList.Count > 0 ? PlUi.Session.Commands.UndoList[0].Label : null;
    static string plA;
    static ClothGarmentKey plTop, plBottom;
    static JObject plLast;
    static string plLastText;
    static bool PlOk => plLast?.Value<bool?>("ok") == true;
    static DrapeSessionResult plEnded;
    static void PlOnEnded(string node, DrapeSessionResult r) { if (node == plA) plEnded = r; }

    /// <summary>Opens a play group; false when -only leaves it out.</summary>
    static bool PlOpen(string id, string title)
    {
        if (!Want(id)) return false;
        current = id;
        rep.AppendLine();
        rep.AppendLine($"== {id} {title}");
        return true;
    }

    static IEnumerator PlCall(object req, double timeoutSec = 300)
    {
        string json = req is string s ? s : JsonConvert.SerializeObject(req);
        var t = PlApp.Bridge.Execute(json);
        float until = Time.realtimeSinceStartup + (float)timeoutSec;
        while (!t.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
        plLastText = t.IsCompleted ? (t.IsFaulted ? "{\"ok\":false,\"error\":\"faulted\"}" : t.Result) : "{\"ok\":false,\"code\":\"timeout\"}";
        try { plLast = JObject.Parse(plLastText); }
        catch (Exception) { plLast = new JObject { ["ok"] = false, ["error"] = "unparsable: " + plLastText }; }
    }

    static IEnumerator PlFrames(int n) => PlayModeHarness.WaitFrames(n);

    static IEnumerator PlIn(params JObject[] events)
    {
        yield return PlCall(new JObject { ["cmd"] = "ui.input", ["events"] = new JArray(events.Cast<object>().ToArray()), ["frames"] = 1 });
        if (!PlOk) Check("ui.input", false, Short(plLastText));
        yield return PlFrames(1);
    }

    static JObject PlPt(Vector2 p, string phase, int button = 0, string mods = null)
    {
        var o = new JObject { ["type"] = "pointer", ["x"] = p.x, ["y"] = p.y, ["phase"] = phase, ["button"] = button, ["clicks"] = 1 };
        if (mods != null) o["mods"] = mods;
        return o;
    }

    static JObject PlWheel(Vector2 p, float delta, string mods = null)
    {
        var o = new JObject { ["type"] = "wheel", ["x"] = p.x, ["y"] = p.y, ["delta"] = delta };
        if (mods != null) o["mods"] = mods;
        return o;
    }

    static JObject PlKey(string key, string mods = null)
    {
        var o = new JObject { ["type"] = "key", ["key"] = key };
        if (mods != null) o["mods"] = mods;
        return o;
    }

    static Vector2 PlOn(Vector3 world) => PlVp.Gizmo.ToPanel(world);

    static bool PlVisible(VisualElement e)
    {
        if (e == null || e.panel == null) return false;
        for (var x = e; x != null; x = x.hierarchy.parent) if (x.resolvedStyle.display == DisplayStyle.None) return false;
        return e.worldBound.width > 0;
    }

    static bool PlShown(VisualElement e) => e != null && e.style.display.value != DisplayStyle.None && e.enabledInHierarchy;

    static IEnumerator PlReveal(VisualElement e)
    {
        for (var x = e?.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is Foldout f && !f.value) f.value = true;
        yield return PlFrames(2);
        for (var x = e?.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is ScrollView sv) sv.ScrollTo(e);
        yield return PlFrames(3);
    }

    /// <summary>The panel shown again when a selection brought the inspector in front of it (the left region they share in this fixture).</summary>
    static IEnumerator PlShowPanel()
    {
        if (PlP != null && PlVisible(PlP)) yield break;
        PlUi.Shell.ShowPanel(DrapeUiModule.PanelId);
        yield return PlFrames(3);
    }

    /// <summary>A click on an element of the panel by name, through ui.input.</summary>
    static IEnumerator PlClick(string name)
    {
        yield return PlShowPanel();
        var e = PlP?.Q(name);
        yield return PlReveal(e);
        if (!Check("the element " + name, e != null && e.panel != null && e.worldBound.width > 0)) yield break;
        yield return PlIn(PlPt(e.worldBound.center, "click"));
        yield return PlFrames(2);
    }

    /// <summary>Runs a group's coroutine by hand: an exception is a FAIL of the group, and the row goes on to write its report.</summary>
    static IEnumerator PlSafe(IEnumerator body)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(body);
        while (stack.Count > 0)
        {
            object cur;
            try
            {
                if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                cur = stack.Peek().Current;
            }
            catch (Exception e)
            {
                Check("the group ran without an exception", false, e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
                yield break;
            }
            if (cur is IEnumerator inner) stack.Push(inner);
            else yield return cur;
        }
    }

    /// <summary>Frames until <paramref name="done"/> holds, by real time (cap seconds).</summary>
    static IEnumerator PlUntil(Func<bool> done, double capSeconds, bool[] ok)
    {
        var sw = Stopwatch.StartNew();
        while (!done() && sw.Elapsed.TotalSeconds < capSeconds) yield return null;
        ok[0] = done();
    }

    /// <summary>One render of the view camera with what the gizmo pass holds (the tool's Draw runs); nothing is read back.</summary>
    static void PlRender()
    {
        var cam = PlVp.ViewCamera;
        var rt = RenderTexture.GetTemporary(Mathf.Max(64, cam.pixelWidth), Mathf.Max(64, cam.pixelHeight), 24, RenderTextureFormat.ARGB32);
        var prevT = cam.targetTexture;
        var prevR = cam.rect;
        PlHost.GizmosIntoTargets = true;
        try
        {
            cam.targetTexture = rt;
            cam.rect = new Rect(0, 0, 1, 1);
            cam.Render();
        }
        finally
        {
            cam.targetTexture = prevT;
            cam.rect = prevR;
            PlHost.GizmosIntoTargets = false;
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    /// <summary>The status bar's line as the view's last frame left it (one render first: the tool keeps its line there).</summary>
    static string PlBar
    {
        get
        {
            PlRender();
            return PlUi.Shell.StatusBar.Hint.text;
        }
    }

    static string PlLine => PlSec?.StatusText ?? "";

    /// <summary>The machine's free physical memory now (GB), or "unknown".</summary>
    static string PlFreeRam()
    {
        try
        {
            using (var c = new PerformanceCounter("Memory", "Available MBytes")) return (c.RawValue / 1024f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " GB";   // a raw counter: its first NextValue read 0
        }
        catch (Exception e) { return "unknown (" + e.GetType().Name + ")"; }
    }

    // ------------------------------------------------------------ the scene: BR-Chan added by the UI's op with the app's defaults

    /// <summary>
    /// scene.new; BR-Chan added as the character list adds her (the UI's op, the app's defaults: her animation as loaded, physics and the look on); the panel in the
    /// tall left region, the view on her chest; three seconds for the look; then <paramref name="cloth"/> made cloth through the panel's «Make cloth», its field
    /// ready (the panel bakes it by itself) and she standing still.
    /// </summary>
    static IEnumerator PlFresh(bool[] ok, params string[] cloth)
    {
        ok[0] = false;
        plA = null;
        var ready = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => AppCore.Current != null && AppCore.Current.Stage != AppStage.Starting && UiHost.Current != null && UiHost.Current.IsReady, 240, ready);
        if (!Check("app and UI ready", ready[0])) yield break;
        if (PlTools.Running) PlTools.End(PlTools.Current);
        HS2Next.Motion.Face.FaceSetup.Seed = 0x5eed;
        yield return PlCall(new { cmd = "scene.new" });
        if (!Check("scene.new", PlOk, Short(plLastText))) yield break;
        var ui = PlUi;
        var add = ui.ShowResult(ui.Ops.AddChara(TestTargets.Abs(targets.visual.female), null, null, -1,
            new CardAddOptions { UseCardState = ui.Options.Bool(OptionDefs.AddUseCardState) }, UiContext.User()));
        if (!Check("the UI's add of BR-Chan", add.Ok && add.NewIds.Count > 0, add.Message)) yield break;
        plA = add.NewIds[0];
        yield return PlayModeHarness.WaitUntil(() => PlRt.FindChara(plA)?.State == RealizationState.Built, 180, ready);
        if (!Check("built", ready[0])) { plA = null; yield break; }
        plTop = PlWorn("clothes:top");
        plBottom = PlWorn("clothes:bottom");
        PlPart.SessionEnded -= PlOnEnded;
        PlPart.SessionEnded += PlOnEnded;
        var root = PlRt.FindChara(plA)?.Root;
        Info($"BR-Chan as added: root {(root ? V(root.transform.position) : "?")}, the feet floor {G(ClothFloor.FeetOf(PlRt.FindChara(plA)))}, the scene's floor {ClothValues.Scene(PlUi.Ops.ClothWorldBlock).Floor}, map loaded {HS2Next.Scenes.Runtime.MapSurface.Of(PlRt).Loaded}");
        Check("Present: BR-Chan wears a readable top and bottom", plTop.Renderer != null && plBottom.Renderer != null, plTop.Renderer + " / " + plBottom.Renderer);
        yield return PlPanelLeft();
        yield return PlayModeHarness.WaitRealtime(3.0);   // the look turns to the new view, as a user's would
        foreach (string part in cloth)
        {
            var key = part == "clothes:top" ? plTop : plBottom;
            yield return PlMakeCloth(key, ready);
            if (!Check("«Make cloth» on " + key.Renderer + " through the panel, the field ready, she stands still", ready[0], PlPart.DrapeField(plA, true).State)) yield break;
        }
        ok[0] = true;
    }

    /// <summary>The panel in the tall left region (for height only; its default region is the bottom), A selected, the view on A's chest.</summary>
    static IEnumerator PlPanelLeft()
    {
        var ui = PlUi;
        ui.Shell.ResetLayout();
        ui.Ops.Select(new[] { plA });   // first: a selection brings the inspector forward in the region the panel shares
        ui.Tool = GizmoTool.Select;
        DrapeUiModule.Show(ui);
        yield return PlFrames(3);
        ui.Shell.MovePanel(DrapeUiModule.PanelId, LayoutRegions.Left);
        ui.Shell.ShowPanel(DrapeUiModule.PanelId);
        ui.Shell.SetSize(ui.Shell.Regions[LayoutRegions.Left], 420f);
        yield return PlFrames(4);
        yield return PlView();
    }

    static IEnumerator PlView()
    {
        var bones = PlRt.FindChara(plA).Context.BodyBones;
        var at = bones.TryGetValue("cf_J_Spine02", out var b) ? b.position : bones["cf_J_Hips"].position;
        PlVp.Camera.SetView(at, new Vector3(8, 180, 0), 30, 23);
        PlVp.Camera.Flush();
        yield return PlFrames(3);
    }

    static Transform PlBone(string name) => PlRt.FindChara(plA)?.Context?.BodyBones != null && PlRt.FindChara(plA).Context.BodyBones.TryGetValue(name, out var t) ? t : null;

    /// <summary>The readable worn renderer of a part with the most vertices.</summary>
    static ClothGarmentKey PlWorn(string part)
    {
        var p = PlPart.Worn(plA)?.FirstOrDefault(x => ClothPartKeys.Same(x.Part, part));
        var w = p?.Renderers.Where(x => x.Readable).OrderByDescending(x => x.Vertices).FirstOrDefault();
        return w?.Key ?? default;
    }

    /// <summary>«Make cloth» through the panel (its garment row, then the button); the inner flaps' removal ended, the field ready, she standing still.</summary>
    static IEnumerator PlMakeCloth(ClothGarmentKey key, bool[] ok)
    {
        ok[0] = false;
        yield return PlShowPanel();
        int gi = PlP == null ? -1 : PlP.Garments.ToList().FindIndex(g => g.Key.Equals(key));
        if (!Check("Present: the panel lists " + key.Renderer, gi >= 0, gi.ToString())) yield break;
        yield return PlClick("drape-garment-" + gi);
        yield return PlClick("drape-make");
        var made = PlP.LastMake;
        yield return PlUntil(() => PlPart.Instance(plA, key) != null && PlPart.DrapeField(plA, true).State == "ready", 30, ok);
        if (!ok[0]) yield break;
        yield return PlUntil(() => made == null || made.Flaps.All(x => x.Done), 120, ok);
        yield return PlStill();
        yield return PlIdle();
        ok[0] = PlPart.Instance(plA, key) != null && PlPart.DrapeField(plA, true).State == "ready";
    }

    /// <summary>A stands still: nothing of its pose moved beyond the tolerance for 0.5 s of real time (cap 10 s).</summary>
    static IEnumerator PlStill()
    {
        var ok = new bool[1];
        yield return PlUntil(() => PlPart.StillFor(plA) >= ClothChara.StillSeconds, 10, ok);
        if (!ok[0]) Check("the character comes to stand still within 10 s", false, G(PlPart.StillFor(plA)));
    }

    /// <summary>A's cloth idle: no session, settle or rest runs (by real time).</summary>
    static IEnumerator PlIdle(double cap = 60)
    {
        var ok = new bool[1];
        yield return PlUntil(() => PlPart.Busy(plA) == ClothBusy.None && !DrapeUndress.TakingOff(plA), cap, ok);
        if (!ok[0]) Check("the cloth comes to rest within " + G(cap) + " s", false, PlPart.Busy(plA).ToString());
    }

    /// <summary>The tool in a mode, by the panel's mode button.</summary>
    static IEnumerator PlMode(string mode)
    {
        if (PlTool != null && PlTool.Mode == mode) yield break;
        if (mode == DrapeTool.ModeOff && PlTool == null) yield break;
        yield return PlClick("drape-mode-" + mode);
        Check("the tool runs in " + mode, mode == DrapeTool.ModeOff ? PlTool == null : PlTool != null && PlTool.Mode == mode, PlTool?.Mode);
    }

    // ------------------------------------------------------------ what the checks read

    /// <summary>A garment's particles as they stand now (a session's own while one runs).</summary>
    static Vector3[] PlNow(ClothGarmentKey key)
    {
        var x = new Vector3[PlPart.Instance(plA, key)?.Particles ?? 0];
        PlPart.ReadParticles(plA, key, x, null, null);
        return x;
    }

    static Vector3 PlMean(Vector3[] x, int[] idx)
    {
        var s = Vector3.zero;
        int n = 0;
        foreach (int i in idx) if (i >= 0 && i < x.Length) { s += x[i]; n++; }
        return n > 0 ? s / n : Vector3.zero;
    }

    /// <summary>The garment's main opening (the panel's first row), or null.</summary>
    static ClothOpeningRow PlMain(ClothGarmentKey key) => PlPart.Openings(plA, key)?.Where(o => o.Opening).OrderBy(o => o.Index).FirstOrDefault(o => o.Main);

    /// <summary>A point of the view where the view's pick meets the garment <paramref name="key"/> of A (its particles where they stand as candidates).</summary>
    static bool PlOnGarment(ClothGarmentKey key, out Vector2 at, out Vector3 world, Func<Vector3, bool> where = null, int cap = 80)
    {
        at = default;
        world = default;
        var wb = PlVp.Element.worldBound;
        var filter = new ToolPickFilter { CharactersOnly = true };
        var x = PlNow(key);
        int stride = Math.Max(1, x.Length / 400);
        var pts = new List<Vector3>();
        for (int i = 0; i < x.Length; i += stride) if (where == null || where(x[i])) pts.Add(x[i]);
        var centre = wb.center;
        int inView = 0;
        var hits = new Dictionary<string, int>();
        foreach (var w in pts.OrderBy(w => (PlOn(w) - centre).sqrMagnitude))
        {
            var p = PlOn(w);
            if (!wb.Contains(p) || PlPanel.Pick(p) != PlVp.Element) continue;
            if (++inView > cap) break;
            var hit = PlTools.Pick(PlVp.RayAt(p), filter);
            string hn = !hit.Hit ? "miss" : hit.Renderer ? hit.Renderer.name : "?";
            hits[hn] = hits.TryGetValue(hn, out int hk) ? hk + 1 : 1;
            if (!hit.Hit || !PlPart.HitOf(hit.Renderer, hit.Triangle, hit.Point, out var h) || !h.Key.Equals(key)) continue;
            if (where != null && !where(hit.Point)) continue;
            at = p;
            world = hit.Point;
            plFind = key.Renderer + ": found after " + inView + " points of the view; the picks hit " + string.Join(", ", hits.Select(kv => kv.Key + " " + kv.Value));
            return true;
        }
        plFind = key.Renderer + ": " + pts.Count + " candidates, " + inView + " in the view; the picks hit " + string.Join(", ", hits.Select(kv => kv.Key + " " + kv.Value));
        return false;
    }

    static string plFind = "";

    /// <summary>The entry's drape: its resource name and the bytes' FNV-1a 64 (bit for bit).</summary>
    static string PlDrapeBlob(ClothGarmentKey key)
    {
        var e = PlUi.Ops.ClothBlock(plA)?.Find(key);
        if (e == null) return "no entry";
        if (e.Drape == null) return "no drape";
        var b = PlUi.Model.File?.Res?.Get(e.Drape);
        if (b == null) return e.Drape + " missing";
        ulong h = 1469598103934665603UL;
        foreach (byte x in b) unchecked { h ^= x; h *= 1099511628211UL; }
        return e.Drape + " " + h.ToString("x16");
    }

    /// <summary>The entry's drape as read from its blob (its tear log), or null.</summary>
    static ClothDrape PlDrape(ClothGarmentKey key)
    {
        var e = PlUi.Ops.ClothBlock(plA)?.Find(key);
        var b = e?.Drape == null ? null : PlUi.Model.File?.Res?.Get(e.Drape);
        return b != null && ClothBlobs.TryReadDrape(b, out var d, out _) ? d : null;
    }

    /// <summary>
    /// How far the two sides of the splits of the operations of <paramref name="kind"/> stand apart now: per added vertex made by a split (b = a), its particle's
    /// distance from its parent's; the median, the largest and the count. Present: the count.
    /// </summary>
    static (float median, float max, int count) PlSides(ClothGarmentKey key, byte kind)
    {
        var d = PlDrape(key);
        var map = PlPart.ParticleOfVertex(plA, key);
        var x = PlNow(key);
        var gaps = new List<float>();
        if (d?.Tear == null || map == null) return (0f, 0f, 0);
        int v = d.Tear.Vertices;
        foreach (var op in d.Tear.Operations)
            foreach (var tv in op.Vertices)
            {
                int me = v++;
                if (op.Kind != kind || !tv.IsSplit || me >= map.Length || tv.A >= map.Length) continue;
                int a = map[tv.A], b = map[me];
                if (a < 0 || b < 0 || a >= x.Length || b >= x.Length || a == b) continue;
                gaps.Add((x[a] - x[b]).magnitude);
            }
        if (gaps.Count == 0) return (0f, 0f, 0);
        gaps.Sort();
        return (gaps[gaps.Count / 2], gaps[gaps.Count - 1], gaps.Count);
    }

    /// <summary>A hole operation's circle: its stored radius and the median distance of its edge vertices (not splits) from their centroid, where they stand now.</summary>
    static (float stored, float median, int count) PlHole(ClothGarmentKey key)
    {
        var d = PlDrape(key);
        var map = PlPart.ParticleOfVertex(plA, key);
        var x = PlNow(key);
        if (d?.Tear == null || map == null) return (0f, 0f, 0);
        int v = d.Tear.Vertices;
        ClothTearOp hole = null;
        var pts = new List<Vector3>();
        foreach (var op in d.Tear.Operations)
        {
            var mine = new List<Vector3>();
            foreach (var tv in op.Vertices)
            {
                int me = v++;
                if (tv.IsSplit || me >= map.Length) continue;
                int b = map[me];
                if (b >= 0 && b < x.Length) mine.Add(x[b]);
            }
            if (op.Kind == ClothTearOp.KindHole) { hole = op; pts = mine; }
        }
        if (hole == null || pts.Count == 0) return (hole?.Radius ?? 0f, 0f, 0);
        var c = Vector3.zero;
        foreach (var p in pts) c += p;
        c /= pts.Count;
        var r = pts.Select(p => (p - c).magnitude).OrderBy(f => f).ToList();
        return (hole.Radius, r[r.Count / 2], r.Count);
    }

    /// <summary>The renderer of a garment under A's holder.</summary>
    static SkinnedMeshRenderer PlRenderer(ClothGarmentKey key) =>
        PlRt.HolderOf(plA)?.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == key.Renderer);

    /// <summary>A's clothes state of a kind (0 on, 1 half, 2 off).</summary>
    static int PlState(int kind) => (PlUi.Model.Find(plA)?.State as CharaNodeState)?.State.Clothes is int[] c && kind < c.Length ? c[kind] : -1;

    /// <summary>The y range of the last PlBounds' vertices that no triangle draws (a garment's strays), and their count.</summary>
    static float plStrayLow, plStrayHigh;
    static int plStrays;

    /// <summary>
    /// A node's drawn surface in world space: the bounds of its renderers' vertices that a triangle references, as drawn now (a skinned renderer baked, since its
    /// renderer bounds can be a fixed box; the lead's ruling of 06:1x); the vertices no triangle references (strays) are measured apart. False without one.
    /// </summary>
    static bool PlBounds(string node, out Bounds b, out int triangles)
    {
        b = default;
        triangles = 0;
        plStrays = 0;
        plStrayLow = float.PositiveInfinity;
        plStrayHigh = float.NegativeInfinity;
        var h = PlRt.HolderOf(node);
        if (!h) return false;
        bool any = false;
        var baked = new Mesh();
        foreach (var r in h.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            Mesh mesh;
            Matrix4x4 m;
            if (r is SkinnedMeshRenderer s)
            {
                if (!s.sharedMesh) continue;
                for (int i = 0; i < s.sharedMesh.subMeshCount; i++) triangles += (int)s.sharedMesh.GetIndexCount(i) / 3;
                s.BakeMesh(baked, false);
                mesh = baked;
                m = s.transform.localToWorldMatrix;
            }
            else
            {
                mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh) continue;
                for (int i = 0; i < mesh.subMeshCount; i++) triangles += (int)mesh.GetIndexCount(i) / 3;
                m = r.transform.localToWorldMatrix;
            }
            // the source mesh's triangles name the vertices drawn (baking keeps the vertex order)
            var src = r is SkinnedMeshRenderer s2 ? s2.sharedMesh : mesh;
            var drawn = new bool[src.vertexCount];
            foreach (int i in src.triangles) if (i >= 0 && i < drawn.Length) drawn[i] = true;
            var verts = mesh.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                var w = m.MultiplyPoint3x4(verts[i]);
                if (i < drawn.Length && !drawn[i])
                {
                    plStrays++;
                    plStrayLow = Mathf.Min(plStrayLow, w.y);
                    plStrayHigh = Mathf.Max(plStrayHigh, w.y);
                    continue;
                }
                if (!any) { b = new Bounds(w, Vector3.zero); any = true; }
                else b.Encapsulate(w);
            }
        }
        UnityEngine.Object.Destroy(baked);
        return any;
    }

    /// <summary>The first grab of A's garments: its reach now (the centre to its target, a point on the hand's surface: R's OG1 measure) and, printed, the body
    /// field's distance at the centre and the nearest body part.</summary>
    static float PlReach(out string detail)
    {
        detail = "";
        var g = (PlUi.Ops.UndressGrabs(plA).Value as List<DrapeGrabRow>)?.FirstOrDefault();
        if (g == null) { detail = "no grab"; return float.NaN; }
        var map = PlPart.ParticleOfVertex(plA, g.Key);
        int c = map != null && g.Vertex >= 0 && g.Vertex < map.Length ? map[g.Vertex] : -1;
        var x = PlNow(g.Key);
        float d = float.NaN;
        string part = "-";
        var cs = PlPart.CharaState(plA);
        if (c >= 0 && c < x.Length && cs?.Field != null) { cs.Field.Sample(x[c], out d, out _); cs.NearestPartName(x[c], out part); }
        detail = "the body field there " + G(d) + ", nearest " + part;
        return g.Reach ?? float.NaN;
    }

    // ------------------------------------------------------------ OP1: Slide mode

    static IEnumerator Play_U1_Slide()
    {
        if (!Want("OP1")) yield break;
        current = "OP1 setup";
        var ok = new bool[1];
        yield return PlFresh(ok, "clothes:bottom");
        if (!ok[0] || !PlOpen("OP1", "«Slide» mode: a 1 s drag along the body moves the nearest opening's ring")) yield break;
        var main = PlMain(plBottom);
        if (!Check("Present: the bottom has a main opening (its waist)", main != null, string.Join(", ", PlPart.Openings(plA, plBottom)?.Select(o => o.Name + (o.Main ? "*" : "")) ?? new string[0]))) yield break;
        var ring = main.Particles;
        var axis = main.Axis.normalized;
        yield return PlMode(DrapeTool.ModeSlide);
        var x0 = PlNow(plBottom);
        // the press on any visible point of the bottom: by the tool's rule (spec 16.3) the opening whose ring passes within 3 x the size of the press point, else the
        // main opening, slides (the lead's ruling after run 2: the bra and the top's lower half lie over the bottom's waist in this view)
        bool found = PlOnGarment(plBottom, out var on, out var w, null, int.MaxValue);   // every candidate in the view, nearest the centre first (the lead's ruling after run 3)
        Info("OP1 the press point's search: " + plFind);
        if (!Check("Present: a visible point of the bottom", found, plFind)) yield break;
        var start = PlMean(x0, ring);
        var tool = PlTool;
        int undos = PlUndos, c0 = tool.Claimed;
        Vector2 to = PlOn(w + axis * 1f);
        yield return PlIn(PlPt(on, "down"));
        if (!Check("the press is claimed (a slide session runs)", tool.Claimed == c0 + 1 && PlPart.SessionOf(plA)?.Mode == DrapeModes.Slide,
            (tool.Claimed - c0) + " " + (PlPart.SessionOf(plA)?.Mode ?? "no session") + " '" + (tool.RefusalText ?? tool.StatusText ?? "") + "'"))
        {
            yield return PlIn(PlPt(on, "up"));
            yield break;
        }
        // the pointer moves 1 unit along the path's screen direction over 1 s of real time
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < PlSecond) yield return PlIn(PlPt(Vector2.Lerp(on, to, (float)Math.Min(1.0, sw.Elapsed.TotalSeconds / PlSecond)), "move"));
        float atRelease = Vector3.Dot(PlMean(PlNow(plBottom), ring) - start, axis);
        double tRelease = sw.Elapsed.TotalSeconds;
        yield return PlIn(PlPt(to, "up"));
        bool catchUp = false, catchLine = false;
        string catchText = PlUi.L10n.Get(DrapeUndress.StatusCatchUp);
        var idle = Stopwatch.StartNew();
        while ((PlPart.Busy(plA) != ClothBusy.None) && idle.Elapsed.TotalSeconds < 60)
        {
            var s = PlPart.SessionOf(plA);
            if (s != null && s.CatchingUp) { catchUp = true; catchLine |= PlBar == catchText; }
            yield return null;
        }
        yield return PlFrames(2);
        float after = Vector3.Dot(PlMean(PlNow(plBottom), ring) - start, axis);
        var r = tool.LastResult;
        Measure($"OP1 slide: the waist's ring {G(atRelease)} along its path at the release ({G(tRelease)} s), {G(after)} after the rest; steps {r?.Steps}, catch-up {r?.CatchUpSteps}, relax {r?.RelaxSteps}, stuck {r?.Stuck}");
        Check("OP1 a 1 s drag along the body: the ring moved >= 0.2 units along its path by the release", atRelease >= 0.2f, G(atRelease));
        Check("OP1 the slide committed: one entry «Slide»", PlUndos == undos + 1 && PlTop == OpLabels.ClothSlide, (PlUndos - undos) + " " + PlTop);
        if (catchUp) Check("OP1 while the stages ran on after the release, the status line read «Finishing the slide to where you let go»", catchLine, catchText);
        else Info("OP1 the stages had caught up by the release (no catch-up line to read)");
        yield return PlMode(DrapeTool.ModeOff);
    }

    // ------------------------------------------------------------ OP2 and OD6: the opening's buttons

    static IEnumerator Play_U2_Buttons()
    {
        if (!Want("OP2")) yield break;
        current = "OP2 setup";
        var ok = new bool[1];
        yield return PlFresh(ok, "clothes:bottom");
        if (!ok[0] || !PlOpen("OP2", "the waist row's «Down 5 cm» and «Up 5 cm» (with OD6's UI side)")) yield break;
        var ui = PlUi;
        yield return PlFrames(4);
        var main = PlMain(plBottom);
        var listed = PlSec?.Openings;
        if (!Check("Present: the section lists the bottom's openings, the main one first and marked so",
            main != null && listed != null && listed.Count > 0 && listed[0].Main && PlP.Q("drape-opening-0-main") != null,
            string.Join(", ", listed?.Select(o => o.Name + (o.Main ? "*" : "")) ?? new string[0]))) yield break;
        string name0 = PlP.Q<Label>("drape-opening-0-name")?.text, outText = PlP.Q<Button>("drape-opening-0-out")?.text, inText = PlP.Q<Button>("drape-opening-0-in")?.text;
        Check("the main row of a bottom reads «Waist»; its button out of the body «Down 5 cm», the other «Up 5 cm»",
            name0 == ui.L10n.Get("drape.opening.waist") && outText == ui.L10n.Get("drape.slide.down") && inText == ui.L10n.Get("drape.slide.up"), name0 + " / " + outText + " / " + inText);
        var ring = main.Particles;
        var axis = main.Axis.normalized;
        foreach (bool outward in new[] { true, false })
        {
            yield return PlIdle();
            var start = PlMean(PlNow(plBottom), ring);
            int undos = PlUndos;
            string button = "drape-opening-0-" + (outward ? "out" : "in"), what = outward ? "«Down 5 cm»" : "«Up 5 cm»";
            var e = PlP.Q(button);
            yield return PlReveal(e);
            string load = Load();
            double still = PlPart.StillFor(plA);
            bool plays = PlPart.Plays(plA);
            plEnded = null;
            var startCentre = PlMean(PlNow(plBottom), ring);
            var sw = Stopwatch.StartNew();
            int f0 = Time.frameCount;
            yield return PlIn(PlPt(e.worldBound.center, "click"));
            float atSecond = 0f;
            bool entryInSecond = false;
            double tSession = double.NaN, tVisible = double.NaN, tEntry = double.NaN;
            int fSecond = 0;
            while (sw.Elapsed.TotalSeconds < PlSecond || double.IsNaN(tEntry) && sw.Elapsed.TotalSeconds < 10.0)
            {
                double now = sw.Elapsed.TotalSeconds;
                float along = Vector3.Dot(PlMean(PlNow(plBottom), ring) - start, axis) * (outward ? 1f : -1f);
                if (double.IsNaN(tSession) && PlPart.SessionOf(plA)?.Mode == DrapeModes.Slide) tSession = now;
                if (double.IsNaN(tVisible) && along >= 0.05f) tVisible = now;
                bool entry = PlUndos == undos + 1 && PlTop == OpLabels.ClothSlide;
                if (double.IsNaN(tEntry) && entry) tEntry = now;
                if (now < PlSecond)
                {
                    atSecond = along;
                    entryInSecond = entry;
                    fSecond = Time.frameCount - f0;
                }
                yield return null;
            }
            int fEntry = Time.frameCount - f0;
            yield return PlIdle();
            yield return PlFrames(2);
            var endCentre = PlMean(PlNow(plBottom), ring);
            float end = Vector3.Dot(endCentre - start, axis) * (outward ? 1f : -1f);
            var r = plEnded;
            float moved = r != null ? Mathf.Abs(r.Moved) : float.NaN;
            Measure($"OP2 {what}: before the click {load}, still for {G(still)} s, plays {plays}; the session began after {G(tSession)} s (the wait for stillness), the first visible motion (>= 0.05) at {G(tVisible)} s, "
                + $"{G(atSecond)} along the start axis at 1.0 s ({fSecond} frames, {G(fSecond / PlSecond)} a second), the entry «Slide» at {G(tEntry)} s ({fEntry} frames, {G(fEntry / Math.Max(1e-3, tEntry))} a second); "
                + $"the session's Moved {G(r?.Moved ?? float.NaN)}, steps {r?.Steps}, relax {r?.RelaxSteps}, settled {r?.Settled}, atEnd {r?.AtEnd}; after the rest {G(end)} along the start axis, the band's centre moved {G((endCentre - startCentre).magnitude)}; entries {PlUndos - undos} {PlTop}");
            Check("OP2 " + what + ": the ring moved >= 0.4 units along its path and the slide committed («Slide») within 1 s", atSecond >= 0.4f && entryInSecond, G(atSecond) + ", entry " + entryInSecond);
            if (outward) Check("OD6 (UI) «Down 5 cm» through the panel: the session's Moved 0.5 +- 0.05 along its path (ON11); one entry", r != null && Mathf.Abs(moved - 0.5f) <= 0.05f && PlUndos == undos + 1,
                "Moved " + G(moved) + " of the commanded " + G(DrapeCallsSlideStep) + " (the start axis " + G(end) + "), entries " + (PlUndos - undos));
        }
        // the lines stand while nothing changes
        int sc = PlSec.StatusChanges, fc = PlP.FieldChanges;
        yield return PlayModeHarness.WaitRealtime(2.0);
        Check("for 2 s with nothing running: the section's status line and the field line unchanged", PlSec.StatusChanges == sc && PlP.FieldChanges == fc,
            (PlSec.StatusChanges - sc) + " / " + (PlP.FieldChanges - fc));
    }

    // ------------------------------------------------------------ OP3, OP4, OC2: take off and put back on

    static IEnumerator Play_U3_TakeOffBottom()
    {
        if (!Want("OP3")) yield break;
        yield return PlTakeOff("OP3", "clothes:bottom", 1, PlBottomOff, true);
    }

    static IEnumerator Play_U4_TakeOffTop()
    {
        if (!Want("OP3T")) yield break;
        yield return PlTakeOff("OP3T", "clothes:top", 0, PlTopOff, false);
    }

    static IEnumerator PlTakeOff(string id, string part, int kind, double bar, bool putBack)
    {
        current = id + " setup";
        var ok = new bool[1];
        yield return PlFresh(ok, part);
        var key = part == "clothes:top" ? plTop : plBottom;
        if (!ok[0] || !PlOpen(id, "«Take off» of " + key.Renderer + (putBack ? ", «Put back on»" : ""))) yield break;
        var ui = PlUi;
        var main = PlMain(key);
        if (!Check("Present: " + key.Renderer + " has a main opening", main != null)) yield break;
        var ring = main.Particles;
        var axis = main.Axis.normalized;
        if (putBack)
        {
            // OC2: a drape before the take-off (the lead's 05:1x point 5): one «Down 5 cm» of the main opening through the panel
            yield return PlFrames(4);
            yield return PlClick("drape-opening-0-out");
            yield return PlIdle();
            yield return PlFrames(2);
        }
        string before = PlDrapeBlob(key);
        var nodes0 = new HashSet<string>(ui.Model.PreOrder().Select(n => n.Id));
        var start = PlMean(PlNow(key), ring);
        int undos = PlUndos;
        string takingOff = ui.L10n.Get(DrapeUndress.StatusTakingOff).Split('{')[0];
        var e = PlP.Q("drape-takeoff");
        yield return PlReveal(e);
        string loadAtStart = Load() + ", free RAM " + PlFreeRam();
        var sw = Stopwatch.StartNew();
        int frame0 = Time.frameCount;
        yield return PlIn(PlPt(e.worldBound.center, "click"));
        float moved = 0f;
        bool line = false, cancelLive = false;
        while (sw.Elapsed.TotalSeconds < PlSecond)
        {
            var x = PlNow(key);
            if (x.Length > 0) moved = Mathf.Max(moved, Vector3.Dot(PlMean(x, ring) - start, axis));
            line |= PlLine.StartsWith(takingOff, StringComparison.Ordinal);
            cancelLive |= PlShown(PlP.Q("drape-takeoff-cancel"));
            yield return null;
        }
        Measure($"{id} within 1 s of «Take off»: the main opening {G(moved)} along its path; the line '{PlLine}'; «Cancel» live {cancelLive}");
        Check(id + " within 1 s: the main opening moved >= 0.2 units, the status line read «Taking off… n %» and «Cancel» was live", moved >= 0.2f && line && cancelLive,
            G(moved) + ", line " + line + ", cancel " + cancelLive);
        // until it ends; the garment's lowest and highest point while it falls (the last sample before stage D) are kept
        float fallLow = float.NaN, fallHigh = float.NaN;
        string lastStage = null;
        var waitEnd = Stopwatch.StartNew();
        while ((DrapeUndress.TakingOff(plA) || PlPart.Busy(plA) != ClothBusy.None) && waitEnd.Elapsed.TotalSeconds < bar + 30)
        {
            var s = PlPart.SessionOf(plA);
            if (s != null && s.Mode == DrapeModes.TakeOff)
            {
                lastStage = s.Stage;
                if (s.Stage == "fall")
                {
                    var x = PlNow(key);
                    if (x.Length > 0) { fallLow = x.Min(p => p.y); fallHigh = x.Max(p => p.y); }
                }
            }
            yield return null;
        }
        ok[0] = !DrapeUndress.TakingOff(plA) && PlPart.Busy(plA) == ClothBusy.None;
        double tEnd = sw.Elapsed.TotalSeconds;
        int frames = Time.frameCount - frame0;
        yield return PlFrames(2);
        var items = ui.Model.PreOrder().Where(n => !nodes0.Contains(n.Id) && n.Kind == NodeKind.Item).Select(n => n.Id).ToList();
        string item = items.FirstOrDefault();
        bool lies = false;
        string where = "no item";
        var knee = PlBone("cf_J_LegLow01_L");
        // the floor of a scene without a map: the lowest foot bone less 0.01 (7.1's floor feet)
        float foot = new[] { "cf_J_Foot01_L", "cf_J_Foot01_R", "cf_J_Toes01_L", "cf_J_Toes01_R" }.Select(n => PlBone(n)).Where(x => x).Select(x => x.position.y).DefaultIfEmpty(0f).Min() - 0.01f;
        if (item != null && PlBounds(item, out var b, out int tris))
        {
            lies = tris > 0 && knee && b.max.y <= knee.position.y && b.min.y >= foot - 0.05f;
            where = "item " + ui.Model.Find(item)?.Label + ": its strays (no triangle) " + plStrays + (plStrays > 0 ? " at y " + G(plStrayLow) + " to " + G(plStrayHigh) : "") + "; its drawn vertices y " + G(b.min.y) + " to " + G(b.max.y) + " (knee " + G(knee ? knee.position.y : float.NaN) + ", the feet floor " + G(foot)
                + "), centre " + V(b.center) + ", " + tris + " triangles";
        }
        Measure($"{id} «Take off» ended after {G(tEnd)} s; entries {PlUndos - undos} {PlTop}; the slot {PlState(kind)}; {where}; the line '{PlLine}'");
        // what the item and the fall were (the lead's 05:1x point 3): every item renderer, the item node, her root, the floor, the fallen shape, the counts
        var ih = item != null ? PlRt.HolderOf(item) : null;
        if (ih)
        {
            Info($"{id} the item node: position {V(ih.position)}, rotation {ih.rotation.eulerAngles.ToString("F2")}");
            int itemVerts = 0;
            foreach (var r in ih.GetComponentsInChildren<Renderer>(true))
            {
                var m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (m) itemVerts += m.vertexCount;
                Info($"{id}   item renderer {r.name} ({r.GetType().Name}, enabled {r.enabled}, active {r.gameObject.activeInHierarchy}): renderer bounds kept for the record; mesh bounds {(m ? V(m.bounds.min) + " - " + V(m.bounds.max) : "none")}, world bounds {V(r.bounds.min)} - {V(r.bounds.max)}, vertices {(m ? m.vertexCount : 0)}");
            }
            var copy = PlRenderer(key);
            Info($"{id} the item's vertices {itemVerts} against the copy's {(copy && copy.sharedMesh ? copy.sharedMesh.vertexCount : -1)} ({key.Renderer})");
        }
        var rootNow = PlRt.FindChara(plA)?.Root;
        string floorMode = ClothValues.Scene(PlUi.Ops.ClothWorldBlock).Floor;
        var fl = new ClothFloor();
        fl.Build(PlRt, PlRt.FindChara(plA), new Bounds(item != null && PlBounds(item, out var ib, out _) ? ib.center : Vector3.zero, Vector3.one), floorMode);
        var res = DrapeUndress.LastTakeOff;
        Info($"{id} her root {(rootNow ? V(rootNow.transform.position) : "?")}; the floor ({floorMode}) under the item: source {fl.Source}, on {fl.On}, heights {(fl.Heights == null ? "none" : G(fl.Heights.Min()) + " - " + G(fl.Heights.Max()))}; the feet {G(ClothFloor.FeetOf(PlRt.FindChara(plA)))}");
        Info($"{id} the fallen shape (the last sample of stage fall; the last stage seen {lastStage}): lowest {G(fallLow)}, highest {G(fallHigh)}");
        if (res != null)
            foreach (var row in res.Instances)
                Info($"{id} the result's instance {row.Renderer}: slide {row.Slide}, lift {row.Lift}, fall {row.Fall}, settled {row.Settled}, aside forward {G(row.AsideForward)}, fall from {G(row.FallFrom)} to {G(row.FallTo)}, lowest {G(row.Lowest)}; moves {string.Join("; ", row.Moves)}");
        Check(id + " the take-off ended: one entry «Take off», the slot off, an item lying on the floor (below the knee, not under the feet)",
            ok[0] && PlUndos == undos + 1 && PlTop == OpLabels.ClothTakeOff && PlState(kind) == 2 && items.Count == 1 && lies,
            G(tEnd) + " s, entries " + (PlUndos - undos) + " " + PlTop + ", slot " + PlState(kind) + ", items " + items.Count + ", " + where);
        // OW11 through the panel: a time bar (spec 17.3: over a bar is a WARN for the lead), apart from the result (the lead's ruling after run 3b)
        var steps = DrapeUndress.LastTakeOff;
        string timing = G(tEnd) + " s, " + frames + " frames (" + G(frames / Math.Max(1e-3, tEnd)) + " a second), steps " + (steps == null ? "?" : steps.SlideSteps + " + " + steps.LiftSteps + " + " + steps.FallSteps)
            + "; at its start " + loadAtStart;
        if (ok[0] && tEnd <= bar) Check("OW11 (UI) " + id + " the take-off within its bar of " + G(bar) + " s", true, timing);
        else Warn("OW11 (UI) " + id + " the take-off took longer than its bar of " + G(bar) + " s: " + timing);
        if (!putBack) yield break;
        // «Put back on»: the garment drawn again at the next frame, the drape as before the take-off, the item kept
        yield return PlFrames(4);
        var pb = PlP.Q("drape-putbackon");
        if (!Check("Present: «Put back on» shown for the garment its state hides", PlShown(pb))) yield break;
        undos = PlUndos;
        yield return PlReveal(pb);
        yield return PlIn(PlPt(pb.worldBound.center, "click"));
        yield return PlFrames(1);
        var smr = PlRenderer(key);
        bool drawn = smr && smr.enabled && smr.gameObject.activeInHierarchy;
        Check("OP4 «Put back on»: the garment drawn again at the next frame, the slot on, one entry «Clothes»", drawn && PlState(kind) == 0 && PlUndos == undos + 1 && PlTop == OpLabels.Clothes,
            "drawn " + drawn + ", slot " + PlState(kind) + ", entries " + (PlUndos - undos) + " " + PlTop);
        string after = PlDrapeBlob(key);
        bool draped = before.StartsWith("no ", StringComparison.Ordinal) == false && !before.EndsWith(" missing", StringComparison.Ordinal);
        Check("OC2 (UI) Present: a drape exists before the take-off; the drape as before the take-off bit for bit, the item kept", draped && after == before && item != null && ui.Model.Find(item) != null,
            "before " + before + " / after " + after);
    }

    // ------------------------------------------------------------ OP5: Loosen

    static IEnumerator Play_U5_Loosen()
    {
        if (!Want("OP5")) yield break;
        current = "OP5 setup";
        var ok = new bool[1];
        yield return PlFresh(ok, "clothes:bottom");
        if (!ok[0] || !PlOpen("OP5", "«Loosen» to 10 cm and released: the garment falls at once")) yield break;
        var row = PlP.Q("drape-loosen");
        var slider = row?.Q<Slider>("slider");
        yield return PlReveal(row);
        var drag = slider?.Q("unity-dragger");
        var track = slider?.Q("unity-drag-container");
        if (!Check("Present: the «Loosen» slider", slider != null && drag != null && track != null)) yield break;
        // the dragger moved to where the slider reads 10 cm (0-50 cm)
        float frac = (10f - slider.lowValue) / (slider.highValue - slider.lowValue);
        var tb = track.worldBound;
        float dw = drag.worldBound.width;
        var from = drag.worldBound.center;
        var to = new Vector2(tb.xMin + dw / 2f + frac * (tb.width - dw), from.y);
        var x0 = PlNow(plBottom);
        int undos = PlUndos;
        yield return PlIn(PlPt(from, "down"), PlPt(Vector2.Lerp(from, to, 0.5f), "move"), PlPt(to, "move"), PlPt(to, "up"));
        yield return PlayModeHarness.WaitRealtime(PlLoosenSeconds);
        float cm = (PlP.GarmentValues?.MaxDistance ?? float.NaN) * 10f;   // the panel's read of the value written
        var x1 = PlNow(plBottom);
        var moves = x0.Length == x1.Length ? x0.Select((p, i) => (x1[i] - p).magnitude).OrderBy(f => f).ToList() : new List<float>();
        float p50 = moves.Count > 0 ? moves[moves.Count / 2] : 0f;
        bool settling = PlPart.Busy(plA) != ClothBusy.None;
        var tSettle = Stopwatch.StartNew();
        yield return PlIdle();   // the history is read after the settle's end (the lead's 05:1x point 4)
        yield return PlFrames(2);
        var list = PlUi.Session.Commands.UndoList;
        string l0 = list.Count > 1 ? list[1].Label : null, l1 = list.Count > 0 ? list[0].Label : null;
        Measure($"OP5 «Loosen» released at {G(cm)} cm: the bottom's particles moved p50 {G(p50)} (max {G(moves.Count > 0 ? moves[moves.Count - 1] : 0f)}) 1.5 s after the release (the settle running then: {settling}, it ended {G(tSettle.Elapsed.TotalSeconds)} s later); entries after it {PlUndos - undos}: {l0}, {l1}");
        Check("Present: the slider set the max distance to 10 cm (+- 1)", Mathf.Abs(cm - 10f) <= 1f, G(cm));
        Check("OP5 the release let the garment fall at once: p50 >= 0.1 units within 1.5 s", p50 >= 0.1f, "p50 " + G(p50));
        Check("OP5 after the settle's end: «Cloth» then «Drape»", PlUndos == undos + 2 && l0 == OpLabels.Cloth && l1 == OpLabels.ClothDrape, "entries " + (PlUndos - undos) + " " + l0 + ", " + l1);
    }

    // ------------------------------------------------------------ OP6: tears when pulled

    static IEnumerator Play_U6_TearPull()
    {
        if (!Want("OP6")) yield break;
        current = "OP6 setup";
        var ok = new bool[1];
        yield return PlFresh(ok, "clothes:top");
        if (!ok[0]) yield break;
        if (!PlOpen("OP6", "«Tears when pulled» on, then a default «Drag» of 1 unit on the top")) yield break;
        var ui = PlUi;
        yield return PlIdle();
        var toggle = PlP.Q("drape-tearable")?.Q<Toggle>("toggle");
        yield return PlReveal(toggle);
        if (!Check("Present: the switch «Tears when pulled»", toggle != null)) yield break;
        var sw = Stopwatch.StartNew();
        yield return PlIn(PlPt(toggle.worldBound.center, "click"));
        string armed = ui.L10n.Format(DrapeUndress.StatusTearArmed, NumberText.Of(ClothValues.DefaultTearLimit, "0.##"));   // the default limit (ClothValues: 3)
        yield return PlUntil(() => PlLine == armed, 0.5, ok);
        Measure($"OP6 the switch: '{PlLine}' after {G(sw.Elapsed.TotalSeconds)} s; tearable {PlP.GarmentValues?.Tearable}");
        Check("OP6 «Tears when pulled» on: the status line names the limit at once (within 0.5 s)", ok[0] && PlP.GarmentValues?.Tearable == true, "'" + PlLine + "' / '" + armed + "'");
        yield return PlMode(DrapeTool.ModeDrag);
        if (!Check("Present: a point of the view on the top", PlOnGarment(plTop, out var on, out _), plFind)) yield break;
        var tool = PlTool;
        int undos = PlUndos;
        // what the press's own steps saw (printed only): its steps, those whose stretch report held an edge over the limit, the most edges over in one step,
        // and the frames whose last step held one (the press splits once a frame, after that frame's last step)
        string probeNode = plA;
        var probeKey = plTop;
        int pSteps = 0, pOver = 0, pMax = 0, pFramesOver = 0, pFrame = -1, pLast = 0;
        float pDepth = 0f;
        ClothPart.SessionStepProbe = (node, i, step) =>
        {
            if (node != probeNode || !i.Key.Equals(probeKey) || i.Sim == null) return;
            int f = Time.frameCount;
            if (f != pFrame)
            {
                if (pLast > 0) pFramesOver++;
                pFrame = f;
            }
            pLast = i.Sim.State.TearOver;
            pSteps++;
            if (pLast > 0) pOver++;
            pMax = Math.Max(pMax, pLast);
            pDepth = tool.Depth;
        };
        float depth;
        // (printed only) the field before the press; the session and the steps seen once the press is claimed and once the wheel moved the target (a target
        // moved before the session's first step does not reach its grab)
        string fieldAtPress = PlPart.DrapeField(plA, true).State, sessionAtPress;
        int stepsAtPress, stepsAtWheel;
        try
        {
            yield return PlIn(PlPt(on, "down"));
            if (!Check("claimed", tool.Pressing)) { yield return PlIn(PlPt(on, "up")); yield break; }
            var si = PlPart.SessionOf(plA);
            sessionAtPress = si == null ? "none" : si.Mode + (si.Stage != null ? " (" + si.Stage + ")" : "") + ", steps " + si.Steps;
            stepsAtPress = pSteps;
            yield return PlIn(PlWheel(on, 15, "shift"));   // 5 notches toward the camera, ten times each: the target 1 unit out of the body's front
            stepsAtWheel = pSteps;
            depth = tool.Depth;
            yield return PlayModeHarness.WaitRealtime(1.0);
            yield return PlIn(PlPt(on, "up"));
        }
        finally { ClothPart.SessionStepProbe = null; }
        if (pLast > 0) pFramesOver++;
        yield return PlIdle();
        yield return PlFrames(2);
        var r = tool.LastResult;
        var sides = PlSides(plTop, ClothTearOp.KindStretch);
        Measure($"OP6 the drag pulled {G(-depth)} toward the camera: splits {r?.Splits}, skipped {r?.Skipped}, pieces {r?.Pieces}; the stretch splits' sides apart: median {G(sides.median)}, max {G(sides.max)} over {sides.count}; entries {PlUndos - undos} {PlTop}");
        Measure($"OP6 the press: the field before it '{fieldAtPress}'; once claimed the session {sessionAtPress} ({stepsAtPress} steps seen), {stepsAtWheel} steps seen once the wheel moved the target");
        Measure($"OP6 the press: {r?.Steps} steps ({pSteps} seen, the wheel's depth at the last {G(-pDepth)}), the grabbed particle moved {G(r?.MovedAtRelease ?? float.NaN)} by the release and {G(r?.Moved ?? float.NaN)} at the commit; "
            + $"steps with an edge over the tear limit {pOver}, the most in one step {pMax}, frames whose last step had one {pFramesOver}; added {r?.Added}, relax steps {r?.RelaxSteps}");
        Check("OP6 the drag tears (>= 1 split) and the tear stands open (its sides >= 0.03 apart, median), one entry «Drag»",
            r != null && r.Splits >= 1 && sides.count > 0 && sides.median >= 0.03f && PlUndos == undos + 1 && PlTop == OpLabels.ClothDrag,
            "splits " + r?.Splits + ", sides " + G(sides.median) + " over " + sides.count + ", entries " + (PlUndos - undos) + " " + PlTop);
        yield return PlMode(DrapeTool.ModeOff);
    }

    // ------------------------------------------------------------ OP7, OP8, OP9: tear, cut, hole, mend

    static IEnumerator Play_U7_TearCutMend()
    {
        if (!Want("OP7")) yield break;
        current = "OP7 setup";
        var ok = new bool[1];
        yield return PlFresh(ok, "clothes:top", "clothes:bottom");
        if (!ok[0]) yield break;
        if (!PlOpen("OP7", "«Tear» mode, «Cut» mode (a line, a click), «Mend the last tear», «Mend all tears»")) yield break;
        var ui = PlUi;
        yield return PlIdle();

        // OP7: a 1 s stroke across the top's front
        yield return PlMode(DrapeTool.ModeTear);
        var tool = PlTool;
        if (Check("Present: a point of the view on the top", PlOnGarment(plTop, out var on, out var w), plFind))
        {
            int undos = PlUndos;
            Vector2 to = PlOn(w + PlVp.ViewCamera.transform.right * 1f);
            yield return PlIn(PlPt(on, "down"));
            if (Check("OP7 the press is claimed", tool.Pressing, "'" + (tool.RefusalText ?? tool.StatusText ?? "") + "'"))
            {
                var sw = Stopwatch.StartNew();
                while (sw.Elapsed.TotalSeconds < PlSecond) yield return PlIn(PlPt(Vector2.Lerp(on, to, (float)Math.Min(1.0, sw.Elapsed.TotalSeconds / PlSecond)), "move"));
                yield return PlIn(PlPt(to, "up"));
                yield return PlIdle();
                yield return PlFrames(2);
                var r = tool.LastResult;
                var sides = PlSides(plTop, ClothTearOp.KindBrush);
                Measure($"OP7 a 1 s stroke ({tool.StrokePoints} points): splits {r?.Splits}, added {r?.Added}, pieces {r?.Pieces}; sides apart median {G(sides.median)}, max {G(sides.max)} over {sides.count}; entries {PlUndos - undos} {PlTop}");
                Check("OP7 a slit along the stroke, its sides >= 0.03 apart (median), one entry «Tear»", r != null && r.Splits > 0 && sides.count > 0 && sides.median >= 0.03f
                    && PlUndos == undos + 1 && PlTop == OpLabels.ClothTear, "splits " + r?.Splits + ", sides " + G(sides.median) + " over " + sides.count + ", entries " + (PlUndos - undos) + " " + PlTop);
            }
            else yield return PlIn(PlPt(on, "up"));
        }

        // a click in Tear mode is a stroke of one point: it touches nothing, makes no entry, and the status line says so (06:45 (4), 07:48)
        yield return PlMode(DrapeTool.ModeTear);
        tool = PlTool;
        if (Check("Present: a point of the view on the top for a click", PlOnGarment(plTop, out var onClick, out _), plFind))
        {
            yield return PlIdle();
            int undos = PlUndos;
            string nothing = ui.L10n.Format(DrapeUndress.StatusNothingStroke, plTop.Renderer);
            yield return PlIn(PlPt(onClick, "down"), PlPt(onClick, "up"));
            yield return PlIdle();
            yield return PlUntil(() => PlLine == nothing, 1.0, ok);
            var r = tool.LastResult;
            Measure($"OP7 a click in Tear mode: committed {r?.Committed}, splits {r?.Splits}, added {r?.Added}; entries {PlUndos - undos}; the line '{PlLine}', the bar '{PlBar}'");
            Check("OP7 a click in Tear mode touches nothing: no entry, and the status line says so", PlUndos == undos && r != null && !r.Committed && ok[0] && PlBar == nothing,
                "entries " + (PlUndos - undos) + ", committed " + r?.Committed + ", '" + PlLine + "'");
        }

        // OP8: a line across the bottom's front; a click on the top
        yield return PlMode(DrapeTool.ModeCut);
        tool = PlTool;
        if (Check("Present: a point of the view on the bottom", PlOnGarment(plBottom, out on, out w, null, int.MaxValue), plFind))   // every candidate (the lead's OP1 ruling)
        {
            int undos = PlUndos;
            Vector2 to = PlOn(w + PlVp.ViewCamera.transform.right * 1f);
            yield return PlIn(PlPt(on, "down"));
            if (Check("OP8 the line's press is claimed", tool.Pressing))
            {
                var sw = Stopwatch.StartNew();
                while (sw.Elapsed.TotalSeconds < 0.5) yield return PlIn(PlPt(Vector2.Lerp(on, to, (float)Math.Min(1.0, sw.Elapsed.TotalSeconds / 0.5)), "move"));
                yield return PlIn(PlPt(to, "up"));
                yield return PlFrames(2);
                yield return PlIdle();
                yield return PlFrames(2);
                var r = tool.LastResult;
                var sides = PlSides(plBottom, ClothTearOp.KindCut);
                Measure($"OP8 a line of {tool.LastCutPoints} points: clipped {r?.Clipped}, added {r?.Added}, splits {r?.Splits}; sides apart median {G(sides.median)}, max {G(sides.max)} over {sides.count}; entries {PlUndos - undos} {PlTop}");
                Check("OP8 a cut along the line, its sides >= 0.03 apart (median), one entry «Cut cloth»", !tool.LastCutHole && sides.count > 0 && sides.median >= 0.03f
                    && PlUndos == undos + 1 && PlTop == OpLabels.ClothCut, "sides " + G(sides.median) + " over " + sides.count + ", entries " + (PlUndos - undos) + " " + PlTop);
            }
            else yield return PlIn(PlPt(on, "up"));
        }
        if (Check("Present: a point of the view on the top for a hole", PlOnGarment(plTop, out on, out _), plFind))
        {
            int undos = PlUndos;
            // (7.3a, the lead's ruling of 2026-11-12) a click cuts a mesh hole only when half the size reaches 1.5 of the garment's mean edges (the top's about
            // 0.15): the default size (0.4, radius 0.2) now draws a small hole (TearLookTest.play QP7), so this click is made at size 0.5 (radius 0.25)
            float size0 = DrapeToolValues.Radius;
            DrapeToolValues.SetRadius(0.5f);
            yield return PlIn(PlPt(on, "down"), PlPt(on, "up"));
            DrapeToolValues.SetRadius(size0);
            yield return PlFrames(2);
            yield return PlIdle();
            yield return PlFrames(2);
            var r = tool.LastResult;
            var hole = PlHole(plTop);
            Measure($"OP8 a click at size 0.5: a hole, removed {r?.Removed}, stored radius {G(hole.stored)}, its circle's median distance from its centre {G(hole.median)} over {hole.count} vertices; entries {PlUndos - undos} {PlTop}");
            Check("OP8 a click: a hole of radius >= 0.1 units (stored and as it stands), one entry «Hole»", tool.LastCutHole && r != null && r.Removed > 0 && hole.stored >= 0.1f && hole.median >= 0.1f
                && PlUndos == undos + 1 && PlTop == OpLabels.ClothHole, "removed " + r?.Removed + ", radius " + G(hole.stored) + " / " + G(hole.median) + ", entries " + (PlUndos - undos) + " " + PlTop);
        }
        yield return PlMode(DrapeTool.ModeOff);

        // OP9: mend the last tear, then all (the top)
        int gi = PlP.Garments.ToList().FindIndex(g => g.Key.Equals(plTop));
        yield return PlClick("drape-garment-" + gi);
        yield return PlFrames(3);
        var inst = PlPart.Instance(plA, plTop);
        int ops0 = inst?.TearOperations ?? 0;
        if (Check("Present: the top carries tear operations", ops0 > 0, ops0.ToString()))
        {
            int undos = PlUndos;
            yield return PlClick("drape-mend-last");
            yield return PlFrames(1);
            int ops1 = PlPart.Instance(plA, plTop)?.TearOperations ?? -1;
            Check("OP9 «Mend the last tear»: one operation fewer at the next frame, one entry «Mend tears»", ops1 == ops0 - 1 && PlUndos == undos + 1 && PlTop == OpLabels.ClothMend,
                ops0 + " -> " + ops1 + ", entries " + (PlUndos - undos) + " " + PlTop);
            yield return PlIdle();
            undos = PlUndos;
            yield return PlClick("drape-mend-tears");
            yield return PlFrames(1);
            var row = PlPart.Instance(plA, plTop);
            var smr = PlRenderer(plTop);
            int n = PlWorn("clothes:top").Vertices, drawn = smr && smr.sharedMesh ? smr.sharedMesh.vertexCount : -1;
            Check("OP9 «Mend all tears»: the garment whole at the next frame (no operation, no added vertex, the copy's n or 2n vertices), one entry «Mend tears»",
                row != null && row.TearOperations == 0 && row.Added == 0 && (drawn == n || drawn == 2 * n) && PlUndos == undos + 1 && PlTop == OpLabels.ClothMend,
                "operations " + row?.TearOperations + ", added " + row?.Added + ", vertices " + drawn + " (n " + n + "), entries " + (PlUndos - undos) + " " + PlTop);
        }
    }

    // ------------------------------------------------------------ OP10, OP11, OP12: grab, follow, release

    static IEnumerator Play_U8_Grab()
    {
        if (!Want("OP10")) yield break;
        current = "OP10 setup";
        var ok = new bool[1];
        yield return PlFresh(ok, "clothes:top");
        if (!ok[0]) yield break;
        if (!PlOpen("OP10", "«Grab» mode to her right hand; an IK drag of the hand with the panel closed; «Release» in the list")) yield break;
        var ui = PlUi;
        // IK on for the hand's later drag (the trial's step 5), before the grab, so the follow measured is the drag's
        yield return PlCall(new { cmd = "ik.enable", key = plA, on = true });
        Check("Present: IK on", PlOk, Short(plLastText));
        yield return PlFrames(5);
        yield return PlStill();
        yield return PlUntil(() => PlPart.DrapeField(plA, true).State == "ready", 10, ok);
        yield return PlIdle();
        string name = DrapeUndress.NodeName(ui, plA);
        string heldText = ui.L10n.Format(DrapeUndress.StatusGrabbed, ui.L10n.Format("drape.target.handR", name));

        // OP10: the hem dragged to her right hand
        var main = PlMain(plTop);
        var hand = PlBone("cf_J_Hand_R");
        if (!Check("Present: the top's hem (its main opening) and her right hand", main != null && hand)) yield break;
        yield return PlMode(DrapeTool.ModeGrab);
        var tool = PlTool;
        var x0 = PlNow(plTop);
        var hem = main.Particles;
        if (!Check("Present: a point of the view on the top's hem", PlOnGarment(plTop, out var on, out _, p => hem.Any(i => i < x0.Length && (x0[i] - p).magnitude < 0.15f)), plFind)) yield break;
        Vector2 at = PlOn(hand.position);
        int undos = PlUndos;
        yield return PlIn(PlPt(on, "down"));
        if (!Check("OP10 the press is claimed", tool.Pressing, "'" + (tool.RefusalText ?? tool.StatusText ?? "") + "'")) { yield return PlIn(PlPt(on, "up")); yield break; }
        for (int k = 1; k <= 6; k++) yield return PlIn(PlPt(Vector2.Lerp(on, at, k / 6f), "move"));
        yield return PlIn(PlPt(at, "up"));
        yield return PlIdle();
        yield return PlFrames(2);
        var grabs = ui.Ops.UndressGrabs(plA).Value as List<DrapeGrabRow> ?? new List<DrapeGrabRow>();
        var g = grabs.FirstOrDefault();
        int centre = -1;
        if (g != null)
        {
            var map = PlPart.ParticleOfVertex(plA, g.Key);
            centre = map != null && g.Vertex >= 0 && g.Vertex < map.Length ? map[g.Vertex] : -1;
        }
        var xg = PlNow(plTop);
        float skin = PlReach(out string skinDetail);   // R's OG1 measure: the centre to its target on the hand's surface
        int begunGrab = PlPart.CharaState(plA)?.FollowsBegun ?? -1;
        string lineNow = PlLine, barNow = PlBar;
        Measure($"OP10 the grab: {grabs.Count} grab(s), target {g?.Target?.Kind} ({tool.LastGrabTarget}), centre particle {centre}, its reach to the hand's surface {G(skin)} ({skinDetail}); the line '{lineNow}', the bar '{barNow}'; entries {PlUndos - undos} {PlTop}");
        Check("OP10 released on her right hand: one entry «Grab», the grab held by her right hand", PlUndos == undos + 1 && PlTop == OpLabels.ClothGrab && grabs.Count == 1 && g.Target?.Kind == DrapeUndress.TargetHandR,
            "entries " + (PlUndos - undos) + " " + PlTop + ", grabs " + grabs.Count + ", target " + g?.Target?.Kind);
        Check("OP10 after the rest the hem's centre within 0.1 units of the hand's skin", !float.IsNaN(skin) && skin <= 0.1f, G(skin));
        Check("OP10 the status line names the hand (the panel's line and the status bar)", lineNow == heldText && barNow == heldText, "'" + lineNow + "' / '" + barNow + "' / '" + heldText + "'");
        if (g == null || centre < 0) yield break;

        // OP11: an IK drag of the hand by 1 unit, the panel closed
        current = "OP11";
        rep.AppendLine();
        rep.AppendLine("== OP11 an IK drag of her right hand by 1 unit, the Drape panel closed and the tool off: the hem follows");
        yield return PlMode(DrapeTool.ModeOff);
        yield return PlCall(new { cmd = "ui.action", action = ActionIds.DrapePanel });   // the panel's region collapses (it is the shown tab)
        yield return PlFrames(3);
        if (DrapeUiModule.PanelShown(ui)) { yield return PlCall(new { cmd = "ui.action", action = ActionIds.DrapePanel }); yield return PlFrames(3); }
        Check("Present: the panel closed, no drape tool", !DrapeUiModule.PanelShown(ui) && PlTool == null);
        yield return PlCall(new { cmd = "select", sub = plA + "/ik/RightHand" });
        Check("Present: the IK handle of her right hand selected", PlOk, Short(plLastText));
        yield return PlIn(PlKey("W"));   // the move tool
        yield return PlFrames(3);
        var gz = PlVp.Gizmo;
        var cam = PlVp.ViewCamera;
        gz.Build(PlHost.GizmoPass, cam);
        // the view centred on the handle at distance 6 (ConstraintTest's path), the gizmo rebuilt
        var cv = PlVp.Camera.Current;
        PlVp.Camera.SetView(gz.PivotWorld, new Vector3(cv.Rot.X, cv.Rot.Y, cv.Rot.Z), 6, cv.Fov);
        PlVp.Camera.Flush();
        yield return PlFrames(4);
        gz.Build(PlHost.GizmoPass, cam);
        // (the lead's ruling after u73_6c1) the arm stands out at full reach in the pose as loaded: the drag goes along the gizmo axis most perpendicular to the
        // arm (the upper arm's root -> the hand), down when that axis is the vertical one, else toward the camera
        var armUp = PlBone("cf_J_ArmUp00_R");
        var armLow = PlBone("cf_J_ArmLow01_R");
        var arm = armUp ? hand.position - armUp.position : Vector3.right;
        var armDir = arm.sqrMagnitude > 1e-8f ? arm.normalized : Vector3.right;
        float armLength = armUp && armLow ? (armLow.position - armUp.position).magnitude + (hand.position - armLow.position).magnitude : float.NaN;
        int axisIndex = -1;
        float bestDot = 2f;
        for (int i = 0; i < 3; i++)
        {
            var a = gz.Axes * (i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward);
            float dd = Mathf.Abs(Vector3.Dot(a, armDir));
            if (dd < bestDot) { bestDot = dd; axisIndex = i; }
        }
        var axisW = gz.Axes * (axisIndex == 0 ? Vector3.right : axisIndex == 1 ? Vector3.up : Vector3.forward);
        bool vertical = Mathf.Abs(axisW.y) >= Mathf.Abs(axisW.x) && Mathf.Abs(axisW.y) >= Mathf.Abs(axisW.z);
        float sgn = vertical ? (axisW.y > 0f ? -1f : 1f) : (Vector3.Dot(axisW, cam.transform.position - gz.PivotWorld) >= 0f ? 1f : -1f);
        var dir = axisW * sgn;
        Info($"OP11 the arm: the upper arm's root to the hand {G(arm.magnitude)}, upper arm + forearm {G(armLength)}; the axis {axisIndex} (|cos| to the arm {G(bestDot)}), the drag {dir}");
        Vector2 grip = default;
        bool found = false;
        var vb = PlVp.Element.worldBound;
        foreach (float f in new[] { 0.9f, 0.75f, 0.6f, 0.45f, 0.3f })
        {
            Vector2 q = PlOn(gz.PivotWorld + axisW * (gz.LengthWorld * f));
            var hh = gz.HitTest(q);
            if (hh.Kind != HandleKind.MoveAxis || hh.Axis != axisIndex || !vb.Contains(q)) continue;
            grip = q;
            found = true;
            break;
        }
        if (!Check("Present: the move gizmo's axis along the hand's outward side can be grabbed", found, "axis " + axisIndex + ", pivot " + gz.PivotWorld)) yield break;
        Vector2 d1 = PlOn(gz.PivotWorld + dir) - PlOn(gz.PivotWorld);
        var handBefore = hand.position;
        var c0 = PlNow(plTop)[centre];
        var ikDriver = IkDriver.Of(PlRt.FindChara(plA));
        string ikBefore = ikDriver?.Effective(HS2Next.Motion.Ik.IkTargetId.RightHand).Pos.ToString() ?? "?";
        int u0 = PlUndos;
        int begunDrag = PlPart.CharaState(plA)?.FollowsBegun ?? -1;
        Info($"OP11 follows begun between the grab and the IK drag: {begunDrag - begunGrab} (the count {begunGrab} -> {begunDrag})");
        yield return PlIn(PlPt(grip, "down"), PlPt(grip + d1 * 0.25f, "move"));
        bool dragging = gz.Dragging;
        yield return PlIn(PlPt(grip + d1 * 0.5f, "move"), PlPt(grip + d1 * 0.75f, "move"), PlPt(grip + d1, "move"), PlPt(grip + d1, "up"));
        var sw = Stopwatch.StartNew();
        Info($"OP11 the IK drag: grip {grip}, the axis's screen length for 1 unit {G(d1.magnitude)} px, the gizmo dragging after the down {dragging}, the IK target {ikBefore} -> {ikDriver?.Effective(HS2Next.Motion.Ik.IkTargetId.RightHand).Pos}, entries {PlUndos - u0} {PlTop}");
        yield return PlFrames(1);
        var handAfter = hand.position;
        float handMoved = (handAfter - handBefore).magnitude;
        var u = (handAfter - c0).normalized;
        double tStart = double.NaN, tNear = double.NaN;
        float lastSkin = float.NaN, lastProgress = 0f;
        float nextSkin = 0f;
        while (sw.Elapsed.TotalSeconds < PlFollowEnd + 1.0 && double.IsNaN(tNear))
        {
            var x = PlNow(plTop);
            if (centre < x.Length)
            {
                lastProgress = Vector3.Dot(x[centre] - c0, u);
                if (double.IsNaN(tStart) && lastProgress >= 0.05f) tStart = sw.Elapsed.TotalSeconds;
                if (sw.Elapsed.TotalSeconds >= nextSkin)
                {
                    nextSkin = (float)sw.Elapsed.TotalSeconds + 0.1f;
                    lastSkin = PlReach(out _);
                    if (lastSkin <= 0.15f) tNear = sw.Elapsed.TotalSeconds;
                }
            }
            yield return null;
        }
        yield return PlIdle();
        Measure($"OP11 the hand moved {G(handMoved)} (axis {axisIndex}): {handBefore} -> {handAfter}, the upper arm's root to the hand {G(armUp ? (handAfter - armUp.position).magnitude : float.NaN)}; the hem's centre started to follow (>= 0.05 toward the hand) at {G(tStart)} s, came within 0.15 of the hand's skin at {G(tNear)} s (last distance {G(lastSkin)}, progress {G(lastProgress)}); the last entry {PlTop}");
        Check("Present: the IK drag moved the hand >= 0.8 units", handMoved >= 0.8f, G(handMoved));
        bool handOk = handMoved >= 0.8f;
        const string notJudged = "not judged: the hand did not move";
        Check("OP11 the held hem has started to move (>= 0.05 units toward the hand) within 1.5 s of the drag's end", handOk && !double.IsNaN(tStart) && tStart <= PlFollowStart,
            handOk ? G(tStart) : notJudged);
        Check("OP11 its centre within 0.15 units of the hand's skin within 4 s", handOk && !double.IsNaN(tNear) && tNear <= PlFollowEnd,
            handOk ? G(tNear) + " (" + G(lastSkin) + ")" : notJudged);

        // OP12: «Release» in the grab list
        current = "OP12";
        rep.AppendLine();
        rep.AppendLine("== OP12 «Release» in the grab list: the grab leaves the list and the overlay at once");
        var quiet = Stopwatch.StartNew();
        yield return PlUntil(() => PlPart.SessionOf(plA) == null, 10.0, ok);
        int begunRelease = PlPart.CharaState(plA)?.FollowsBegun ?? -1;
        Info($"OP12 no session after {G(quiet.Elapsed.TotalSeconds)} s ({ok[0]}); entries now {PlUndos}, the top {PlTop}; follows begun since the grab {begunRelease - begunGrab}, since the IK drag {begunRelease - begunDrag}");
        yield return PlCall(new { cmd = "select", keys = new[] { plA } });
        yield return PlPanelLeft();
        yield return PlMode(DrapeTool.ModeGrab);
        tool = PlTool;
        yield return PlayModeHarness.WaitRealtime(DrapeTool.GrabsSeconds + 0.3);   // the tool reads the grabs four times a second, the panel too
        PlRender();
        int drawn0 = tool.DrawnGrabs, listed0 = PlSec.Grabs.Count;
        var rel = PlP.Q("drape-grab-0-release");
        if (!Check("Present: the list holds the grab and the tool draws its handle", listed0 == 1 && drawn0 == 1 && rel != null, listed0 + " / " + drawn0)) yield break;
        undos = PlUndos;
        yield return PlReveal(rel);
        yield return PlIn(PlPt(rel.worldBound.center, "click"));
        yield return PlFrames(1);
        PlRender();
        int listed1 = PlSec.Grabs.Count, drawn1 = tool.DrawnGrabs;
        bool rowGone = PlP.Q("drape-grab-0") == null;
        Check("OP12 at once (the next frame): the grab out of the list and out of the overlay", listed1 == 0 && rowGone && drawn1 == 0, listed1 + " rows, element gone " + rowGone + ", drawn " + drawn1);
        yield return PlIdle();
        yield return PlFrames(2);
        var left = ui.Ops.UndressGrabs(plA).Value as List<DrapeGrabRow> ?? new List<DrapeGrabRow>();
        Check("OP12 then one entry «Release grab» and the garment holds no grab", PlUndos == undos + 1 && PlTop == OpLabels.ClothRelease && left.Count == 0,
            "entries " + (PlUndos - undos) + " " + string.Join(", ", PlUi.Session.Commands.UndoList.Take(Math.Max(0, PlUndos - undos)).Select(e => e.Label)) + ", grabs " + left.Count);
        yield return PlMode(DrapeTool.ModeOff);
        yield return PlCall(new { cmd = "ik.enable", key = plA, on = false });
    }

    // ------------------------------------------------------------ OP10E: a follow whose target does not stand still (6c)

    static IEnumerator Play_U8b_Endless()
    {
        if (!Want("OP10E")) yield break;
        current = "OP10E setup";
        var ok = new bool[1];
        yield return PlFresh(ok, "clothes:top");
        if (!ok[0]) yield break;
        var ui = PlUi;
        // HERO107 added by the UI's op beside her, his Idle_00 playing: a hand that never stands still
        var add = ui.ShowResult(ui.Ops.AddChara(TestTargets.Abs(targets.visual.male), null, null, -1,
            new CardAddOptions { UseCardState = ui.Options.Bool(OptionDefs.AddUseCardState) }, UiContext.User()));
        if (!Check("the UI's add of HERO107", add.Ok && add.NewIds.Count > 0, add.Message)) yield break;
        string hero = add.NewIds[0];
        yield return PlayModeHarness.WaitUntil(() => PlRt.FindChara(hero)?.State == RealizationState.Built, 180, ok);
        if (!Check("HERO107 built", ok[0])) yield break;
        var her = PlRt.FindChara(plA).Root.transform.position;
        ui.Ops.SetTransform(new[] { hero }, new Vector3(her.x - 4f, her.y, her.z), null, null, UiContext.User());
        yield return PlCall(new { cmd = "chara.anime", key = hero, group = 19, category = 0, no = 0, time = 0f, speed = 1f });
        Check("Present: his Idle_00 at speed 1", PlOk, Short(plLastText));
        yield return PlPanelLeft();
        yield return PlStill();
        yield return PlIdle();
        if (!PlOpen("OP10E", "a follow whose target does not stand still: its line, the busy text, Esc with the tool, «Cancel» with no tool")) yield break;
        var hand = PlRt.FindChara(hero)?.Context?.BodyBones is var hb && hb != null && hb.TryGetValue("cf_J_Hand_L", out var hl) ? hl : null;
        var main = PlMain(plTop);
        if (!Check("Present: her top's hem and his left hand", main != null && hand)) yield break;
        yield return PlMode(DrapeTool.ModeGrab);
        var tool = PlTool;
        var x0 = PlNow(plTop);
        var hem = main.Particles;
        if (!Check("Present: a point of the view on the top's hem", PlOnGarment(plTop, out var on, out _, p => hem.Any(i => i < x0.Length && (x0[i] - p).magnitude < 0.15f), int.MaxValue), plFind)) yield break;
        Vector2 at = PlOn(hand.position);
        int undos = PlUndos;
        yield return PlIn(PlPt(on, "down"));
        for (int k = 1; k <= 6; k++) yield return PlIn(PlPt(Vector2.Lerp(on, at, k / 6f), "move"));
        yield return PlIn(PlPt(at, "up"));
        // the grab, then the automatic follow that does not end
        var sw = Stopwatch.StartNew();
        DrapeSessionInfo s = null;
        yield return PlUntil(() => (s = PlPart.SessionOf(plA)) != null && s.Mode == DrapeModes.Follow && s.Automatic && s.Endless, 8.0, ok);
        double tEndless = sw.Elapsed.TotalSeconds;
        string endless = s != null && s.Following != null ? ui.L10n.Format(DrapeUndress.StatusFollowEndless, DrapeUndress.TargetText(ui, s.Following)) : null;
        yield return PlayModeHarness.WaitRealtime(DrapePanel.RefreshSeconds);   // the section's line is refreshed with the panel (the bar every frame)
        yield return PlFrames(2);
        string line = PlLine, bar = PlBar;
        Measure($"OP10E the grab to {tool.LastGrabTarget}; entries {PlUndos - undos} {PlTop}; the follow automatic and endless after {G(tEndless)} s; the line '{line}', the bar '{bar}'");
        Check("OP10E the grab made («Grab»), then an automatic follow that does not end: the status line says so and names the target", ok[0] && PlUndos >= undos + 1 && line == endless && bar == endless,
            "endless " + ok[0] + " after " + G(tEndless) + " s, '" + line + "' / '" + endless + "'");
        // another edit of her cloth is busy, and says what she follows
        int toasts0 = ui.Toasts?.History.Count ?? 0;
        yield return PlClick("drape-opening-0-out");
        var news = ui.Toasts?.History.Skip(toasts0).ToList() ?? new List<string>();
        Check("OP10E a slide while it follows is refused busy, naming what she follows", news.Any(n => n.Contains(DrapeFindings.BusyTool) && n.Contains("follows")), string.Join(" | ", news));
        // Esc with the drape tool running stops it: the shape back, no entry, and no follow while the target keeps moving
        int u1 = PlUndos;
        yield return PlIn(PlKey("Escape"));
        yield return PlFrames(2);
        bool stopped = PlPart.SessionOf(plA) == null && PlTool == null;
        int again = 0;
        var hold = Stopwatch.StartNew();
        while (hold.Elapsed.TotalSeconds < 2.0) { if (PlPart.SessionOf(plA)?.Mode == DrapeModes.Follow) again++; yield return null; }
        Check("OP10E Esc (the drape tool running) stops the follow: the tool ends, no session, no entry, no follow for 2 s while the target moves", stopped && PlUndos == u1 && again == 0,
            "stopped " + stopped + ", entries " + (PlUndos - u1) + ", frames with a follow " + again);
        // with no tool and the panel shown: his hand stands still once (the grab is followed again), then moves; «Cancel» stops the new follow
        yield return PlCall(new { cmd = "chara.anime", key = hero, group = 19, category = 0, no = 0, time = 0f, speed = 0f });
        yield return PlayModeHarness.WaitRealtime(1.5);
        yield return PlIdle(30);
        yield return PlCall(new { cmd = "chara.anime", key = hero, group = 19, category = 0, no = 0, time = 0f, speed = 1f });
        yield return PlShowPanel();
        yield return PlUntil(() => (s = PlPart.SessionOf(plA)) != null && s.Mode == DrapeModes.Follow && s.Automatic, 8.0, ok);
        yield return PlayModeHarness.WaitRealtime(DrapePanel.RefreshSeconds * 2);
        var cancel = PlP.Q("drape-takeoff-cancel");
        bool shown = PlShown(cancel);
        Check("Present: no drape tool; an automatic follow runs again and the panel shows «Cancel»", PlTool == null && ok[0] && shown, "tool " + (PlTool?.Mode ?? "none") + ", follow " + ok[0] + ", cancel shown " + shown);
        if (shown)
        {
            int u2 = PlUndos;
            yield return PlClick("drape-takeoff-cancel");
            yield return PlFrames(2);
            bool off = PlPart.SessionOf(plA) == null;
            again = 0;
            hold = Stopwatch.StartNew();
            while (hold.Elapsed.TotalSeconds < 2.0) { if (PlPart.SessionOf(plA)?.Mode == DrapeModes.Follow) again++; yield return null; }
            Check("OP10E with no tool, the panel's «Cancel» stops the follow: no session, no entry, no follow for 2 s", off && PlUndos == u2 && again == 0,
                "stopped " + off + ", entries " + (PlUndos - u2) + ", frames with a follow " + again);
        }
        yield return PlCall(new { cmd = "chara.anime", key = hero, group = 19, category = 0, no = 0, time = 0f, speed = 0f });
    }
}
