// DrapeTest.play (Phase 7.2 package U): the drape tool and the Drape panel in Editor play with the app and the UI (port 17990), BR-Chan and
// HERO107 of Tools/targets.json with the idle row standing still (no other animation), input through ui.input and the panel through ui.state and its widgets; judged by the
// tool, the cloth part, the blocks and the history. A picture stays in memory and is judged by numbers; none is written. Groups:
//   DF4   «Make cloth» from the panel: one entry «Cloth» with the use, the masks at coverage and avoidOthers, then «Inner flaps» when the field is ready; cloth.use alone writes
//         neither. With it, the panel and the section: the panel appears when asked for (lazily, the View menu, the bottom region), the section «Cloth» stands in the State
//         tab before the bake's, the ragdoll's and the stains' sections, a closed panel and a closed section read nothing
//   DF6   a renderer hidden by its clothes state is listed so and a press where it was is not claimed
//   DD11  claims: a garment that is not cloth, a live one, one without a ready field, a character whose motion plays: not claimed, the camera acts, the status line says why; a
//         still cloth garment of a paused character: claimed
//   DD3   no relax: Alt at the release and the middle button during the press commit with 0 relax steps; a plain release relaxes
//   DD4   cancel: Esc and the right button during a drag: the drape bit-equal to before, no entry
//   DD5   the wheel: 5 notches move the drag's target 0.1 along the camera's forward axis, Shift 1.0
//   DU3   an undo during a drag cancels it first, then undoes the entry before
//   DD12  the overlays: the ring, the crosses (at most 4,000) and the lines; a capture with the tool running equals one without
//   DD13  the keys: [ and ] scale the size by 0.8 and 1.25, Shift + [ ] the strength by 0.05; Q W E R X H F reach the app
//   DW14  the hover asks the view at most once per 50 ms of real time
//   DD10  the Button mode: a press and a release on the top (the release's point found by the view's pick, 0.15-0.4 from the press): a button that pulls the
//         two points within the gap («Button»), removed by a right press near its end («Button»); Shift: a seam that keeps the distance; a release where the
//         view's pick is not the top, and a click, make nothing and the status line says why (7.2 trial)
//   DD8   Push (7.2 trial): a 1 s left press at the panel's size and strength moves the centre >= 0.005 outward after the commit, a right press >= 0.005 inward
//         (from a clean start: the top's drape reset and nothing frozen; the lead's ruling, 7.2 trial 2)
//   DO7   the Layers list writes the layer values (one entry «Cloth»)
//   DD16  the owner's case (7.2 trial 2): BR-Chan added by the UI's op with the app's defaults (her animation «初期ポーズ» at speed 1, the clock running, physics
//         and the look on): (i) «Make cloth» from the panel: the field ready and the line «ready» within 1.5 s, then ready for 3 s with the line unchanged, the
//         panel's field bar unchanged and no bake, and a press on the top claimed; (ii) Idle_00 at speed 1 (it moves): the line asks to stop the motion with the
//         pause key, no «Bake», for 2 s no change and no bake, and a press refused; (iii) the scene paused: as (i), the field baked by the UI itself;
//         (iv) the panel hidden behind the inspector, the tool on, Idle_00 again, then the pause: the field ready within 1.5 s with no click (the tool's own
//         bake), a press on the top claimed; (v) the panel's region collapsed and opened again (a layout rebuild): the tool stays on in Drag
// The fixture follows the stillness rule of 7.2 trial 2 (the lead's ruling): UField waits until A stands still (0.5 s), DD11's press without a ready field
// waits for that too, and the panel's own bake is off in every group but DD16.
// Parts are found by name (Play_<part>); -only DD3+DD11 picks groups, -report <path> keeps a run apart.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.Api.Unity;
using HS2Next.App;
using HS2Next.App.Commands;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using HS2Next.UI.Viewport;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

public static partial class DrapeTest
{
    /// <summary>The play row's port.</summary>
    public const int PlayPort = 17990;
    static string PlayReport => Arg("-report") ?? Path.Combine(OutDir, "drape_play_report.txt");
    static string PlayUserData => "Spike/out/drape/play_userdata";
    static string PlayLaunch =>
        "{\"app\":{\"autoStart\":true},\"ui\":{\"enabled\":true,\"language\":\"en\"},\"userData\":\"" + PlayUserData + "\",\"bridge\":{\"port\":" + (Arg("-port") ?? PlayPort.ToString()) +
        ",\"outputDir\":\"Spike/out/drape/play_out\",\"allowQuit\":false}}";

    public static void RunPlay()
    {
        Directory.CreateDirectory(OutDir);
        File.WriteAllText(PlayReport, "SUMMARY: 0 PASS, 1 FAIL\nDrapeTest.play: started, no result yet\n", new UTF8Encoding(false));
        PlayModeHarness.Start("DrapeTest.PlayMain", PlayReport, 30, true, PlayLaunch);
    }

    static IEnumerator PlayMain()
    {
        Begin();
        DrapePanel.AutoBake = false;   // the panel's own bake only in DD16 (the other groups meet a field that is not ready)
        var sw = Stopwatch.StartNew();
        rep.AppendLine($"DrapeTest.play (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}, screen {Screen.width}x{Screen.height}); {Load()}");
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
            if (body != null) yield return USafe(body);
        }
        if (UTools != null && UTools.Running) UTools.End(UTools.Current);
        End(PlayReport, sw, "DrapeTest.RunPlay (play mode)");
        Debug.Log($"DRAPE PLAY TEST DONE: {passes} PASS, {fails} FAIL");
        PlayModeHarness.ExitCode = fails > 0 ? 1 : 0;
    }

    // ------------------------------------------------------------ the app, the UI, input

    static AppCore UApp => AppCore.Current;
    static UiHost UHost => UiHost.Current;
    static UiContext UUi => UHost?.Context;
    static ToolHost UTools => UUi?.Tools;
    static ViewportHost UVp => UUi.Viewport;
    static IPanel UPanel => UHost?.Root?.panel;
    static SceneRuntime URt => UApp.Runtime;
    static ClothPart UPart => URt.GetPart<ClothPart>();
    static DrapePanel UP => DrapePanel.Current;
    static DrapeTool UTool => UTools?.Current as DrapeTool;
    static int UUndos => UUi.Session.Commands.UndoList.Count;
    static string UTop => UUi.Session.Commands.UndoList.Count > 0 ? UUi.Session.Commands.UndoList[0].Label : null;
    static string uA, uB;
    static ClothGarmentKey uTop, uBottom;
    static JObject pLast;
    static string pLastText;
    static bool POk => pLast?.Value<bool?>("ok") == true;

    /// <summary>Opens a play group; false when -only leaves it out.</summary>
    static bool UOpen(string id, string title)
    {
        if (!Want(id)) return false;
        current = id;
        rep.AppendLine();
        rep.AppendLine($"== {id} {title}");
        return true;
    }

    /// <summary>One bridge request in real frames; the reply lands in pLast.</summary>
    static IEnumerator PCall(object req, double timeoutSec = 300)
    {
        string json = req is string s ? s : JsonConvert.SerializeObject(req);
        var t = UApp.Bridge.Execute(json);
        float until = Time.realtimeSinceStartup + (float)timeoutSec;
        while (!t.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
        pLastText = t.IsCompleted ? (t.IsFaulted ? "{\"ok\":false,\"error\":\"faulted\"}" : t.Result) : "{\"ok\":false,\"code\":\"timeout\"}";
        try { pLast = JObject.Parse(pLastText); }
        catch (Exception) { pLast = new JObject { ["ok"] = false, ["error"] = "unparsable: " + pLastText }; }
    }

    static IEnumerator PFrames(int n) => PlayModeHarness.WaitFrames(n);

    static IEnumerator UIn(params JObject[] events)
    {
        yield return PCall(new JObject { ["cmd"] = "ui.input", ["events"] = new JArray(events.Cast<object>().ToArray()), ["frames"] = 1 });
        if (!POk) Check("ui.input", false, Short(pLastText));
        yield return PFrames(1);
    }

    static JObject UPt(Vector2 p, string phase, int button = 0, string mods = null)
    {
        var o = new JObject { ["type"] = "pointer", ["x"] = p.x, ["y"] = p.y, ["phase"] = phase, ["button"] = button, ["clicks"] = 1 };
        if (mods != null) o["mods"] = mods;
        return o;
    }

    static JObject UWheel(Vector2 p, float delta, string mods = null)
    {
        var o = new JObject { ["type"] = "wheel", ["x"] = p.x, ["y"] = p.y, ["delta"] = delta };
        if (mods != null) o["mods"] = mods;
        return o;
    }

    static JObject UKey(string key, string mods = null)
    {
        var o = new JObject { ["type"] = "key", ["key"] = key };
        if (mods != null) o["mods"] = mods;
        return o;
    }

    static JObject[] UDrag(Vector2 p) => new[] { UPt(p, "down"), UPt(p + new Vector2(30, 12), "move"), UPt(p + new Vector2(60, 24), "move"), UPt(p + new Vector2(60, 24), "up") };

    static string UCam()
    {
        var t = UVp.ViewCamera.transform;
        return t.position.ToString("F4") + " " + t.rotation.ToString("F4");
    }

    static Vector2 UOn(Vector3 world) => UVp.Gizmo.ToPanel(world);

    static bool UVisible(VisualElement e)
    {
        if (e == null || e.panel == null) return false;
        for (var x = e; x != null; x = x.hierarchy.parent) if (x.resolvedStyle.display == DisplayStyle.None) return false;
        return e.worldBound.width > 0;
    }

    static IEnumerator UReveal(VisualElement e)
    {
        for (var x = e?.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is Foldout f && !f.value) f.value = true;
        yield return PFrames(2);
        for (var x = e?.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is ScrollView sv) sv.ScrollTo(e);
        yield return PFrames(3);
    }

    /// <summary>A click on an element of the panel by name, through ui.input.</summary>
    static IEnumerator UClick(string name)
    {
        if (UP == null || !UVisible(UP))
        {
            UUi.Shell.ShowPanel(DrapeUiModule.PanelId);   // a selection may have brought the inspector forward in the region
            yield return PFrames(3);
        }
        var e = UP?.Q(name);
        yield return UReveal(e);
        if (!Check("the element " + name, e != null && e.panel != null)) yield break;
        yield return UIn(UPt(e.worldBound.center, "click"));
        yield return PFrames(2);
    }

    /// <summary>Runs a group's coroutine by hand: an exception is a FAIL of the group, and the row goes on to write its report.</summary>
    static IEnumerator USafe(IEnumerator body)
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
                // dispose what is left, innermost first, so the suspended coroutines run their finally blocks
                while (stack.Count > 0)
                {
                    var en = stack.Pop();
                    try { (en as IDisposable)?.Dispose(); }
                    catch (Exception de) { UnityEngine.Debug.LogWarning("USafe dispose: " + de.Message); }
                }
                yield break;
            }
            if (cur is IEnumerator inner) stack.Push(inner);
            else yield return cur;
        }
    }

    /// <summary>Frames until <paramref name="done"/> holds, by real time (cap seconds); true when it held.</summary>
    static IEnumerator UUntil(Func<bool> done, double capSeconds, bool[] ok)
    {
        var sw = Stopwatch.StartNew();
        while (!done() && sw.Elapsed.TotalSeconds < capSeconds) yield return null;
        ok[0] = done();
    }

    // ------------------------------------------------------------ the scene

    /// <summary>
    /// BR-Chan in front, HERO107 aside, both standing still in the idle row at time 0 (physics and the look off), the clock running; BR-Chan's top as cloth with its field
    /// ready; the panel shown in the left region (for height; its default region is the bottom); the view on BR-Chan's chest. Once per row.
    /// </summary>
    static IEnumerator UScene()
    {
        if (uA != null && UUi?.Model.Find(uA) != null) yield break;
        var ok = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => AppCore.Current != null && AppCore.Current.Stage != AppStage.Starting && UiHost.Current != null && UiHost.Current.IsReady, 240, ok);
        if (!Check("app and UI ready", ok[0])) yield break;
        HS2Next.Motion.Face.FaceSetup.Seed = 0x5eed;
        yield return PCall(new { cmd = "scene.new" });
        Check("scene.new", POk, Short(pLastText));
        yield return PCall(new { cmd = "chara.load", path = femaleRel, sex = "female" });
        Check("chara.load female", POk, Short(pLastText));
        uA = Key(pLast);
        yield return PCall(new { cmd = "chara.load", path = maleRel, sex = "male" });
        Check("chara.load male", POk, Short(pLastText));
        uB = Key(pLast);
        yield return PlayModeHarness.WaitUntil(() => URt.FindChara(uA)?.State == RealizationState.Built && URt.FindChara(uB)?.State == RealizationState.Built, 180, ok);
        if (!Check("both built", ok[0])) { uA = uB = null; yield break; }
        foreach (string k in new[] { uA, uB })
        {
            yield return PCall(new { cmd = "chara.motion", key = k, physics = false, look = false });
            yield return PCall(new { cmd = "chara.anime", key = k, group = 19, category = 0, no = 0, time = 0f, speed = 0f });
        }
        var ui = UUi;
        var pos = ui.Model.Find(uA).Doc.Transform.Pos;
        ui.Ops.SetTransform(new[] { uB }, new Vector3(pos.X + 14, pos.Y, pos.Z), null, null, UiContext.User());
        yield return PFrames(3);
        uTop = WornKey(uA, "clothes:top");
        uBottom = WornKey(uA, "clothes:bottom");
        Check("Present: BR-Chan wears a readable top and bottom", uTop.Renderer != null && uBottom.Renderer != null, uTop.Renderer + " / " + uBottom.Renderer);
        yield return UPanelLeft();
    }

    /// <summary>The panel in the tall left region (for height only; its default region is the bottom), A selected, the view on A's chest.</summary>
    static IEnumerator UPanelLeft()
    {
        var ui = UUi;
        ui.Shell.ResetLayout();
        ui.Ops.Select(new[] { uA });   // first: a selection brings the inspector forward in the region the panel shares
        ui.Tool = HS2Next.UI.GizmoTool.Select;
        DrapeUiModule.Show(ui);
        yield return PFrames(3);
        ui.Shell.MovePanel(DrapeUiModule.PanelId, LayoutRegions.Left);
        ui.Shell.ShowPanel(DrapeUiModule.PanelId);
        ui.Shell.SetSize(ui.Shell.Regions[LayoutRegions.Left], 420f);
        yield return PFrames(4);
        yield return UView();
    }

    /// <summary>The readable worn renderer of a part with the most vertices.</summary>
    static ClothGarmentKey WornKey(string node, string part)
    {
        var p = UPart.Worn(node)?.FirstOrDefault(x => ClothPartKeys.Same(x.Part, part));
        var w = p?.Renderers.Where(x => x.Readable).OrderByDescending(x => x.Vertices).FirstOrDefault();
        return w?.Key ?? default;
    }

    static IEnumerator UView()
    {
        var bones = URt.FindChara(uA).Context.BodyBones;
        var at = bones.TryGetValue("cf_J_Spine02", out var b) ? b.position : bones["cf_J_Hips"].position;
        UVp.Camera.SetView(at, new Vector3(8, 180, 0), 30, 23);
        UVp.Camera.Flush();
        yield return PFrames(3);
    }

    /// <summary>A garment of A as cloth (still) through the op, its field ready for the pose now.</summary>
    static IEnumerator UCloth(ClothGarmentKey key, bool[] ok)
    {
        var ui = UUi;
        if (UPart.Instance(uA, key) == null)
            ui.ShowResult(ui.Ops.ClothUse(uA, key.Part, key.Renderer, true, ClothPartEntry.ModeStill, false, UiContext.User()));
        yield return PFrames(2);
        yield return UField(ok);
        ok[0] = ok[0] && UPart.Instance(uA, key) != null;
    }

    /// <summary>A's field ready for the pose now (a bake asked when it is not), by real time; then A standing still (a press is claimed only then, 7.2 trial 2).</summary>
    static IEnumerator UField(bool[] ok)
    {
        var f = UPart.DrapeField(uA, true);
        if (f.State != "ready" && f.State != "baking") UUi.ShowResult(UUi.Ops.ClothBake(uA));
        yield return UUntil(() => UPart.DrapeField(uA, true).State == "ready", 120, ok);
        yield return UStill();
    }

    /// <summary>A stands still: nothing of its pose moved beyond the tolerance for 0.5 s of real time (ClothPart.StillFor; cap 10 s).</summary>
    static IEnumerator UStill()
    {
        var ok = new bool[1];
        yield return UUntil(() => UPart.StillFor(uA) >= ClothChara.StillSeconds, 10, ok);
        if (!ok[0]) Check("the character comes to stand still within 10 s", false, G(UPart.StillFor(uA)));
    }

    /// <summary>A's cloth idle: no session, settle or rest runs (by real time).</summary>
    static IEnumerator UIdle()
    {
        var ok = new bool[1];
        yield return UUntil(() => UPart.Busy(uA) == ClothBusy.None, 60, ok);
        if (!ok[0]) Check("the cloth comes to rest within 60 s", false, UPart.Busy(uA).ToString());
    }

    /// <summary>The tool in a mode, by the panel's mode button.</summary>
    static IEnumerator UMode(string mode)
    {
        if (UTool != null && UTool.Mode == mode) yield break;
        yield return UClick("drape-mode-" + mode);
        Check("the tool runs in " + mode, mode == DrapeTool.ModeOff ? UTool == null : UTool != null && UTool.Mode == mode, UTool?.Mode);
    }

    /// <summary>A point of the view where the view's pick meets the garment <paramref name="key"/> of A as a cloth instance (or, for one that is not cloth, its renderer).</summary>
    static bool UOnGarment(ClothGarmentKey key, out Vector2 at, Func<Vector3, bool> where = null)
    {
        at = default;
        var wb = UVp.Element.worldBound;
        var filter = new ToolPickFilter { CharactersOnly = true };
        var smrs = URt.HolderOf(uA).GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.name == key.Renderer).ToList();
        if (smrs.Count == 0) { uFind = "no renderer " + key.Renderer; return false; }
        // candidates: the garment's particles where it stands now when it is cloth (a drape is not where the source's box says), else a grid over its box
        var pts = new List<Vector3>();
        var inst = UPart.Instance(uA, key);
        if (inst != null)
        {
            var x = new Vector3[inst.Particles];
            int n = UPart.ReadParticles(uA, key, x, null, null);
            int stride = Math.Max(1, n / 120);
            for (int i = 0; i < n; i += stride) pts.Add(x[i]);
        }
        else
        {
            var b = smrs[0].bounds;
            for (int i = 0; i < 81; i++) pts.Add(b.center + new Vector3(b.extents.x * ((i % 9) / 8f - 0.5f) * 1.4f, b.extents.y * ((i / 9) / 8f - 0.5f) * 1.4f, 0));
        }
        int inView = 0, picked = 0;
        var hits = new Dictionary<string, int>();
        var centre = wb.center;
        foreach (var w in pts.OrderBy(w => (UOn(w) - centre).sqrMagnitude))
        {
            var p = UOn(w);
            if (!wb.Contains(p) || UPanel.Pick(p) != UVp.Element) continue;
            inView++;
            if (inView > 60) break;
            var hit = UTools.Pick(UVp.RayAt(p), filter);
            string name = !hit.Hit ? "miss" : hit.Renderer ? hit.Renderer.name : "?";
            hits[name] = hits.TryGetValue(name, out int k) ? k + 1 : 1;
            bool mine = hit.Hit && (smrs.Contains(hit.Renderer as SkinnedMeshRenderer) || (UPart.HitOf(hit.Renderer, hit.Triangle, hit.Point, out var h) && h.Key.Equals(key)));
            if (!mine) continue;
            picked++;
            if (where != null && !where(hit.Point)) continue;
            at = p;
            return true;
        }
        uFind = key.Renderer + ": " + pts.Count + " candidates, " + inView + " in the view (view " + wb + "), hits " + string.Join(", ", hits.Select(kv => kv.Key + " " + kv.Value))
            + "; bounds " + smrs[0].bounds.center.ToString("F2") + " " + smrs[0].bounds.size.ToString("F2") + ", renderers " + smrs.Count + ", enabled " + smrs[0].enabled;
        return false;
    }

    static string uFind = "";

    /// <summary>The bits of a garment's particles as they stand now (a drape's skinned now) and its drape's resource name.</summary>
    static string UDrape(ClothGarmentKey key)
    {
        var inst = UPart.Instance(uA, key);
        if (inst == null) return "none";
        var x = new Vector3[inst.Particles];
        int n = UPart.ReadParticles(uA, key, x, null, null);
        var e = UUi.Ops.ClothBlock(uA)?.Find(key);
        return Bits(x.Take(n)).ToString("x16") + " " + (e?.Drape ?? "-");
    }

    /// <summary>A particle's world position now.</summary>
    static Vector3 UParticle(ClothGarmentKey key, int i)
    {
        var inst = UPart.Instance(uA, key);
        if (inst == null || i < 0 || i >= inst.Particles) return default;
        var x = new Vector3[inst.Particles];
        UPart.ReadParticles(uA, key, x, null, null);
        return x[i];
    }

    /// <summary>The status line's tool part as the view's last frame left it (one render of the view first: the tool keeps its line there).</summary>
    static string UStatus
    {
        get
        {
            URender();
            return UUi.Shell.StatusBar.Hint.text;
        }
    }

    /// <summary>One render of the view camera with what the gizmo pass holds (the tool's Draw runs); nothing is read back.</summary>
    static void URender()
    {
        var cam = UVp.ViewCamera;
        var rt = RenderTexture.GetTemporary(Mathf.Max(64, cam.pixelWidth), Mathf.Max(64, cam.pixelHeight), 24, RenderTextureFormat.ARGB32);
        var prevT = cam.targetTexture;
        var prevR = cam.rect;
        UHost.GizmosIntoTargets = true;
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
            UHost.GizmosIntoTargets = false;
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    // ------------------------------------------------------------ DF4: the panel, the section, «Make cloth»

    static IEnumerator Play_U1_Panel()
    {
        if (!Want("DF4")) yield break;
        current = "DF4";
        var ok = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => AppCore.Current != null && AppCore.Current.Stage != AppStage.Starting && UiHost.Current != null && UiHost.Current.IsReady, 240, ok);
        if (!UOpen("DF4", "«Make cloth» from the panel; the panel and the section")) yield break;
        if (!Check("app and UI ready", ok[0])) yield break;
        var ui = UUi;
        var sh = ui.Shell;
        // the panel appears when asked for
        string file = Path.Combine(ui.Options.ConfigDir, LayoutDocument.FileName);
        bool listed = File.Exists(file) && File.ReadAllText(file, Encoding.UTF8).Contains("\"" + DrapeUiModule.PanelId + "\"");
        bool registered = ui.Registry.Panels.TryGet(DrapeUiModule.PanelId, out _);
        Check("at the start the panel is registered only when the layout lists it", registered == listed, registered + " / " + listed);
        Check("the action stands in the manifest and in the registry", ActionManifest.Contains(ActionIds.DrapePanel) && ui.Registry.Actions.TryGet(ActionIds.DrapePanel, out _));
        if (DrapeUiModule.PanelShown(ui))
        {
            yield return PCall(new { cmd = "ui.action", action = ActionIds.DrapePanel });
            yield return PFrames(3);
        }
        Check("the panel is not shown before it is asked for", !DrapeUiModule.PanelShown(ui));
        yield return PlayModeHarness.WaitUntil(() => UPanel.visualTree.Q("tb-view") != null && UPanel.visualTree.Q("tb-view").worldBound.width > 0 && !float.IsNaN(UPanel.visualTree.Q("tb-view").worldBound.x), 10, ok);
        var menu = UPanel.visualTree.Q("tb-view");
        string seen = "";
        for (int attempt = 0; attempt < 3 && UPanel.visualTree.Q("menu-item-" + ActionIds.DrapePanel) == null; attempt++)
        {
            ui.Menus?.CloseAll();
            yield return PFrames(3);
            yield return UIn(UPt(menu.worldBound.center, "click"));
            yield return PFrames(3);
            var boxes = UPanel.visualTree.Query(className: "hs-menu").ToList();
            seen += "click " + (attempt + 1) + " at " + menu.worldBound.center + ": " + boxes.Count + " menu(s), " + boxes.Sum(b => b.Query(className: "hs-menu__item").ToList().Count) + " items; ";
        }
        Check("the View menu lists the panel", UPanel.visualTree.Q("menu-item-" + ActionIds.DrapePanel) != null, seen);
        ui.Menus?.CloseAll();
        yield return PFrames(2);
        yield return PCall(new { cmd = "ui.action", action = ActionIds.DrapePanel });
        Check("ui.action drape.panel opens it", POk && DrapeUiModule.PanelShown(ui), Short(pLastText));
        yield return PFrames(4);
        yield return PCall(new { cmd = "ui.state" });
        var row = (pLast["panels"] as JArray)?.FirstOrDefault(p => (string)p["id"] == DrapeUiModule.PanelId);
        Check("ui.state: the panel is visible in the bottom region", row != null && (bool?)row["visible"] == true && (string)row["region"] == LayoutRegions.Bottom, row?.ToString(Formatting.None));
        Check("its title is the feature's name", ui.L10n.Get(DrapeUiModule.TitleKey) == "Drape" && UP != null && UVisible(UP));
        yield return PCall(new { cmd = "ui.action", action = ActionIds.DrapePanel });
        yield return PFrames(3);
        Check("the action again collapses it", !DrapeUiModule.PanelShown(ui));
        sh.ResetLayout();
        yield return PFrames(3);
        Check("«Reset layout» leaves the bottom region collapsed", sh.Regions[LayoutRegions.Bottom].Collapsed && !DrapeUiModule.PanelShown(ui));

        yield return UScene();
        if (uA == null) yield break;
        var panel = UP;
        // a closed panel reads nothing
        int r0 = panel.Reads;
        yield return PlayModeHarness.WaitRealtime(0.8);
        Check("Present: shown, the panel reads", panel.Reads - r0 >= 2, (panel.Reads - r0).ToString());
        yield return PCall(new { cmd = "ui.action", action = ActionIds.DrapePanel });
        yield return PFrames(3);
        int reads = panel.Reads;
        ui.Session.Set(uB, "transform.pos", new Vec3(20, 0, 0), UiContext.User());
        yield return PlayModeHarness.WaitRealtime(0.8);
        Check("a closed panel reads nothing", !DrapeUiModule.PanelShown(ui) && panel.Reads == reads, (panel.Reads - reads) + " reads");
        yield return PCall(new { cmd = "undo" });

        // the section «Cloth» in the State tab
        sh.FocusPanel("inspector");
        yield return PFrames(3);
        var root = sh.PanelRoot("inspector");
        var insp = root as InspectorPanel ?? root?.Q<InspectorPanel>();
        insp?.Chara?.ShowTab("state");
        yield return PFrames(4);
        var section = UPanel.visualTree.Q<DrapeSection>();
        if (Check("the section stands in the State tab, closed", section != null && !section.Fold.value, (insp?.Chara != null) + " " + (section != null)))
        {
            var bake = UPanel.visualTree.Q<BakeSection>();
            int at = section.parent.IndexOf(section), n = section.parent.childCount;
            // (7.4) «Hair physics» stands right after «Cloth»
            var chains = UPanel.visualTree.Q<ChainsSection>();
            Check("it stands at the end of the tab's own rows, then «Hair physics», before the bake's, the ragdoll's and the stains' sections", bake != null && chains != null && at == n - 5
                && section.parent.IndexOf(chains) == n - 4 && section.parent.IndexOf(bake) == n - 3, at + " of " + n);
            int sr = section.Reads;
            yield return PFrames(30);
            Check("a closed section reads nothing", section.Reads == sr, (section.Reads - sr).ToString());
            section.Fold.value = true;
            yield return PFrames(3);
            Check("Present: open, it reads", section.Reads > sr, (section.Reads - sr).ToString());
            var rows = section.Q("drape-section-list");
            Check("opened: a row per worn garment, the top among them", rows != null && rows.childCount >= 2 && section.Q<Label>("drape-section-row-0-name") != null, rows?.childCount.ToString());
            var open = section.Q<Button>("drape-section-open");
            yield return UReveal(open);
            yield return UIn(UPt(open.worldBound.center, "click"));
            yield return PFrames(4);
            Check("«Open in panel» shows the panel", DrapeUiModule.PanelShown(ui) && UP != null);
            section.Fold.value = false;
            yield return PFrames(2);
        }
        yield return UPanelLeft();   // the panel back in the left region for the groups

        // cloth.use alone writes neither the masks nor avoidOthers
        int undos = UUndos;
        yield return PCall(new { cmd = "cloth.use", key = uA, part = "clothes:bottom" });
        Check("cloth.use on the bottom", POk, Short(pLastText));
        var block = ui.Ops.ClothBlock(uA);
        var eb = block?.Find(uBottom);
        Check("cloth.use alone: one entry «Cloth», no masks member, avoidOthers not written", UUndos == undos + 1 && UTop == OpLabels.Cloth && block != null && block.Masks.IsEmpty && eb != null
            && eb.Values.ToJObject()[ClothValues.AvoidOthers] == null, (UUndos - undos) + " " + UTop + " masks empty " + block?.Masks.IsEmpty);
        yield return PCall(new { cmd = "cloth.use", key = uA, part = "clothes:bottom", on = false });

        // «Make cloth» on the top through the panel
        int gi = UP.Garments.ToList().FindIndex(g => g.Key.Equals(uTop));
        if (!Check("Present: the panel lists the top", gi >= 0, gi.ToString())) yield break;
        yield return UClick("drape-garment-" + gi);
        Check("a click on the row chooses the garment", UP.Garment.HasValue && UP.Garment.Value.Equals(uTop));
        undos = UUndos;
        var labels0 = ui.Session.Commands.UndoList.Select(x => x.Label).ToList();
        yield return UClick("drape-make");
        block = ui.Ops.ClothBlock(uA);
        var et = block?.Find(uTop);
        Check("«Make cloth»: one entry «Cloth»", UUndos == undos + 1 && UTop == OpLabels.Cloth, (UUndos - undos) + " " + UTop);
        Check("Present: the masks member stands, its three switches at coverage", block != null && !block.Masks.IsEmpty && block.Masks.AppliedUpper == ClothMaskSet.Coverage
            && block.Masks.AppliedLower == ClothMaskSet.Coverage && block.Masks.AppliedBra == ClothMaskSet.Coverage, block?.Masks.AppliedUpper + " " + block?.Masks.AppliedLower + " " + block?.Masks.AppliedBra);
        Check("the same entry holds the use and avoidOthers true", et != null && (bool?)et.Values.ToJObject()[ClothValues.AvoidOthers] == true && UPart.Instance(uA, uTop) != null);
        yield return UField(ok);
        Check("the field comes ready", ok[0], UPart.DrapeField(uA, true).State);
        var made = UP.LastMake;
        Check("Present: «Make cloth» started the flap removal (the setup switch on)", made != null && made.Flaps.Count == 1, made == null ? "no result" : made.Flaps.Count + " removals");
        yield return UUntil(() => made == null || made.Flaps.All(x => x.Done), 120, ok);
        yield return PFrames(2);
        var def1 = ClothEdits.DefinitionOf(ui.Ops.ClothBlock(uA).Find(uTop), ui.Model.File?.Res, out _);
        int removed = def1?.RemovedCount ?? 0;
        Measure("DF4 inner flaps removed on BR-Chan's top: " + removed + " triangles; the removal " + (made?.Flaps.FirstOrDefault()?.Result?.Code ?? "ok"));
        if (removed > 0) Check("then «Inner flaps», its own entry, when the field is ready", UUndos == undos + 2 && UTop == OpLabels.ClothFlaps, (UUndos - undos) + " " + UTop);
        else Check("no inner flap found: no second entry", UUndos == undos + 1, (UUndos - undos) + " " + UTop);
    }

    // ------------------------------------------------------------ DF6, DD11: what a press claims

    static IEnumerator Play_U2_Claims()
    {
        if (!Want("DF6") && !Want("DD11")) yield break;
        current = "claims setup";
        yield return UScene();
        if (uA == null) yield break;
        var ok = new bool[1];
        yield return UCloth(uTop, ok);
        if (!Check("the top is cloth with its field ready", ok[0])) yield break;
        yield return UMode(DrapeTool.ModeDrag);
        var ui = UUi;
        if (UOpen("DD11", "claims"))
        {
            var tool = UTool;
            var cases = new List<string>();
            // a garment that is not cloth: the bottom
            if (Check("Present: a point of the view on the bottom (not cloth)", UOnGarment(uBottom, out var onB), onB + " " + uFind))
            {
                string cam = UCam();
                int claimed = tool.Claimed;
                yield return UIn(UPt(onB, "down"));
                yield return PFrames(1);
                bool held = UTools.PressHeld;
                string st = UStatus;
                yield return UIn(UPt(onB + new Vector2(30, 12), "move"), UPt(onB + new Vector2(60, 24), "move"), UPt(onB + new Vector2(60, 24), "up"));
                Check("not cloth: not claimed, the camera acts, the status line says why", !held && tool.Claimed == claimed && UCam() != cam && st == ui.L10n.Get(DrapeTool.StatusNotCloth), held + " " + st);
                cases.Add("not cloth");
                yield return UView();
            }
            // a live garment: the bottom as live cloth
            yield return PCall(new { cmd = "cloth.use", key = uA, part = "clothes:bottom", mode = "live" });
            yield return PFrames(3);
            if (POk && UOnGarment(uBottom, out var onL))
            {
                int claimed = tool.Claimed;
                yield return UIn(UPt(onL, "down"));
                yield return PFrames(1);
                bool held = UTools.PressHeld;
                string st = UStatus;
                yield return UIn(UPt(onL, "up"));
                Check("a live garment: not claimed, the status line says why", !held && tool.Claimed == claimed && st == ui.L10n.Get(DrapeTool.StatusLive), held + " " + st);
                cases.Add("live");
            }
            else Check("Present: the bottom as live cloth under the view", false, Short(pLastText));
            yield return PCall(new { cmd = "cloth.use", key = uA, part = "clothes:bottom", on = false });
            yield return PFrames(2);
            // no ready field: another pose
            yield return PCall(new { cmd = "chara.anime", key = uA, group = 19, category = 0, no = 0, time = 0.5f, speed = 0f });
            yield return PFrames(3);
            yield return UStill();   // a press is claimed only on a character standing still (7.2 trial 2)
            string fs = UPart.DrapeField(uA, true).State;
            if (Check("Present: the field is of another pose", fs != "ready", fs) && Check("Present: a point of the view on the top (another pose)", UOnGarment(uTop, out var onT), uFind))
            {
                int claimed = tool.Claimed;
                yield return UIn(UPt(onT, "down"));
                yield return PFrames(1);
                bool held = UTools.PressHeld;
                string st = UStatus;
                yield return UIn(UPt(onT, "up"));
                string after = UPart.DrapeField(uA, true).State;
                Check("no ready field: not claimed, the status says to bake, the press asked for the bake", !held && tool.Claimed == claimed && st == ui.L10n.Get(DrapeTool.StatusBakeFirst)
                    && (after == "baking" || after == "ready"), held + " " + st + " " + after);
                cases.Add("no field");
                if (after == "baking")
                {
                    yield return UIn(UPt(onT, "down"));
                    yield return PFrames(1);
                    bool held2 = UTools.PressHeld;
                    string st2 = UStatus;
                    yield return UIn(UPt(onT, "up"));
                    Check("while it bakes: not claimed, the status gives the progress", !held2 && st2.StartsWith(ui.L10n.Get(DrapeTool.StatusBaking).Split('(')[0].Trim(), StringComparison.Ordinal), st2);
                    cases.Add("baking");
                }
                else Info("the bake ended before a second press: the baking line was not met (" + after + ")");
            }
            yield return UField(ok);
            // the motion plays
            yield return PCall(new { cmd = "chara.anime", key = uA, group = 19, category = 0, no = 0, time = 0.5f, speed = 1f });
            yield return PCall(new { cmd = "scene.pause", paused = false });
            yield return PFrames(3);
            if (UOnGarment(uTop, out var onP))
            {
                int claimed = tool.Claimed;
                yield return UIn(UPt(onP, "down"));
                yield return PFrames(1);
                bool held = UTools.PressHeld;
                string st = UStatus;
                yield return UIn(UPt(onP, "up"));
                Check("the motion plays: not claimed, the status line says why", !held && tool.Claimed == claimed && st == ui.L10n.Get(DrapeTool.StatusPause), held + " " + st);
                cases.Add("plays");
            }
            yield return PCall(new { cmd = "chara.anime", key = uA, group = 19, category = 0, no = 0, time = 0f, speed = 0f });
            yield return PFrames(3);
            yield return UField(ok);
            // a still cloth garment of a character standing still: claimed
            if (Check("Present: a point of the view on the top", UOnGarment(uTop, out var onC), onC + " " + uFind))
            {
                int claimed = tool.Claimed, undos = UUndos;
                string cam = UCam();
                yield return UIn(UPt(onC, "down"));
                yield return PFrames(1);
                Check("a still cloth garment: claimed, a session runs, the camera stays", UTools.PressHeld && tool.Pressing && tool.Claimed == claimed + 1 && UPart.SessionOf(uA) != null && UCam() == cam,
                    UTools.PressHeld + " " + (UPart.SessionOf(uA)?.Mode ?? "no session"));
                yield return UIn(UKey("Escape"));
                yield return UIn(UPt(onC, "up"));
                yield return UIdle();
                Check("its cancel made no entry", UUndos == undos, (UUndos - undos).ToString());
                cases.Add("claimed");
            }
            Check("Present: each case met", cases.Count >= 5, string.Join(", ", cases));
        }
        if (UOpen("DF6", "a renderer hidden by its clothes state"))
        {
            var tool = UTool;
            bool found = UOnGarment(uTop, out var onH);
            yield return PCall(new { cmd = "chara.clothes", key = uA, states = new { top = 2 } });
            yield return PFrames(4);
            var rowsNow = DrapeCallsGarments();
            var row = rowsNow.FirstOrDefault(g => g.Key.Equals(uTop));
            Check("the panel lists the top «Hidden by its clothes state»", row != null && row.State == StudioOps.DrapeStateHidden, row?.State);
            int claimed = tool.Claimed;
            if (Check("Present: the point where the top was", found, uFind))
            {
                yield return UIn(UPt(onH, "down"));
                yield return PFrames(1);
                bool held = UTools.PressHeld;
                yield return UIn(UPt(onH, "up"));
                Check("a press there is not claimed", !held && tool.Claimed == claimed, held.ToString());
            }
            yield return PCall(new { cmd = "chara.clothes", key = uA, states = new { top = 0 } });
            yield return PFrames(4);
            yield return UField(ok);
        }
    }

    static List<DrapeGarmentRow> DrapeCallsGarments()
    {
        var r = UUi.Ops.DrapeGarments(uA);
        return r.Ok && r.Value is List<DrapeGarmentRow> l ? l : new List<DrapeGarmentRow>();
    }

    // ------------------------------------------------------------ DD3, DD4, DD5, DU3: a drag

    static IEnumerator Play_U3_Drag()
    {
        if (!new[] { "DD3", "DD4", "DD5", "DU3" }.Any(Want)) yield break;
        current = "drag setup";
        yield return UScene();
        if (uA == null) yield break;
        var ok = new bool[1];
        yield return UCloth(uTop, ok);
        if (!Check("the top is cloth with its field ready", ok[0])) yield break;
        yield return UMode(DrapeTool.ModeDrag);
        var ui = UUi;
        if (UOpen("DD3", "no relax"))
        {
            foreach (var how in new[] { "plain", "alt", "middle" })
            {
                yield return UIdle();
                if (!Check("Present: a point of the view on the top (" + how + ")", UOnGarment(uTop, out var on), uFind)) continue;
                var tool = UTool;
                int undos = UUndos;
                yield return UIn(UPt(on, "down"));
                if (!Check("claimed (" + how + ")", tool.Pressing)) { yield return UIn(UPt(on, "up")); continue; }
                yield return UIn(UPt(on + new Vector2(0, 30), "move"), UPt(on + new Vector2(0, 60), "move"));
                yield return PFrames(10);
                if (how == "middle")
                {
                    yield return UIn(UPt(on + new Vector2(0, 60), "down", 2), UPt(on + new Vector2(0, 61), "move"));
                    yield return UIn(UPt(on + new Vector2(0, 61), "up", 2), UPt(on + new Vector2(0, 61), "up"));
                }
                else yield return UIn(UPt(on + new Vector2(0, 60), "up", 0, how == "alt" ? "alt" : null));
                yield return UIdle();
                var r = tool.LastResult;
                if (how == "plain")
                    Check("a plain release rests, then one entry «Drag»", r != null && r.Committed && r.RelaxSteps > 0 && UUndos == undos + 1 && UTop == OpLabels.ClothDrag,
                        r == null ? "no result" : "relax " + r.RelaxSteps + ", settled " + r.Settled + ", entries " + (UUndos - undos) + " " + UTop);
                else
                    Check((how == "alt" ? "Alt at the release" : "the middle button during the press") + ": committed with 0 relax steps, one entry «Drag»",
                        r != null && r.Committed && r.RelaxSteps == 0 && UUndos == undos + 1 && UTop == OpLabels.ClothDrag, r == null ? "no result" : "relax " + r.RelaxSteps + ", entries " + (UUndos - undos));
                if (r != null) Measure("DD3 " + how + ": steps " + r.Steps + ", relax " + r.RelaxSteps + ", moved " + G(r.Moved));
            }
        }
        if (UOpen("DD4", "cancel"))
        {
            foreach (var how in new[] { "Esc", "right" })
            {
                yield return UIdle();
                if (!Check("Present: a point of the view on the top (" + how + ")", UOnGarment(uTop, out var on), uFind)) continue;
                var tool = UTool;
                string before = UDrape(uTop);
                int undos = UUndos;
                yield return UIn(UPt(on, "down"));
                if (!Check("claimed (" + how + ")", tool.Pressing)) { yield return UIn(UPt(on, "up")); continue; }
                int centre = UPart.SessionOf(uA) != null ? CentreOf(tool) : -1;
                var start = UParticle(uTop, centre);
                yield return UIn(UPt(on + new Vector2(0, 40), "move"), UPt(on + new Vector2(0, 80), "move"));
                yield return PFrames(20);
                float moved = (UParticle(uTop, centre) - start).magnitude;
                Check("Present: the drag had moved the garment > 0.1", moved > 0.1f, G(moved));
                if (how == "Esc")
                {
                    yield return UIn(UKey("Escape"));
                    yield return UIn(UPt(on + new Vector2(0, 80), "up"));
                }
                else
                {
                    yield return UIn(UPt(on + new Vector2(0, 80), "down", 1), UPt(on + new Vector2(0, 81), "move"));
                    yield return UIn(UPt(on + new Vector2(0, 81), "up", 1), UPt(on + new Vector2(0, 81), "up"));
                }
                yield return UIdle();
                yield return PFrames(2);
                string after = UDrape(uTop);
                Check(how + " during the drag: the drape bit-equal to before, no entry, the tool goes on", after == before && UUndos == undos && UTool == tool && !tool.Pressing,
                    before + " / " + after + ", entries " + (UUndos - undos));
            }
        }
        if (UOpen("DD5", "the wheel"))
        {
            yield return UIdle();
            if (Check("Present: a point of the view on the top", UOnGarment(uTop, out var on), uFind))
            {
                var tool = UTool;
                yield return UIn(UPt(on, "down"));
                if (Check("claimed", tool.Pressing))
                {
                    var t0 = tool.Target;
                    var fwd = tool.Forward;
                    string cam = UCam();
                    yield return UIn(UWheel(on, -15));
                    var t1 = tool.Target;
                    Check("5 notches: the target 0.1 along the camera's forward axis", (t1 - t0 - fwd * 0.1f).magnitude < 1e-4f && Mathf.Abs(tool.Depth - 0.1f) < 1e-5f,
                        G((t1 - t0).magnitude) + " along " + G(Vector3.Dot(t1 - t0, fwd)));
                    yield return UIn(UWheel(on, -15, "shift"));
                    var t2 = tool.Target;
                    Check("Shift: 1.0", (t2 - t1 - fwd * 1.0f).magnitude < 1e-4f, G(Vector3.Dot(t2 - t1, fwd)));
                    Check("the wheel is the tool's during a drag: the camera stays", UCam() == cam, UCam());
                    yield return UIn(UKey("Escape"));
                }
                yield return UIn(UPt(on, "up"));
                yield return UIdle();
                string cam2 = UCam();
                yield return UIn(UWheel(on, -3));
                Check("with no drag the wheel zooms as ever", UCam() != cam2);
                yield return UView();
            }
        }
        if (UOpen("DU3", "an undo during a drag"))
        {
            yield return UIdle();
            if (Check("Present: a point of the view on the top", UOnGarment(uTop, out var on), uFind))
            {
                var tool = UTool;
                // an entry to take back first
                yield return UIn(UPt(on, "down"), UPt(on + new Vector2(20, 0), "move"));
                yield return PFrames(5);
                yield return UIn(UPt(on + new Vector2(20, 0), "up", 0, "alt"));
                yield return UIdle();
                int undos = UUndos, redos = ui.Session.Commands.RedoList.Count;
                string top = UTop, drapeAfterFirst = UDrape(uTop);
                if (!Check("Present: a point of the view on the top after the first drag", UOnGarment(uTop, out on), uFind)) yield break;   // the garment moved under the point
                int claimed = tool.Claimed;
                yield return UIn(UPt(on, "down"), UPt(on + new Vector2(0, 50), "move"));
                Check("the second press is claimed", tool.Claimed == claimed + 1, (tool.Claimed - claimed) + " " + (tool.StatusKey ?? "no status") + " " + UPart.Busy(uA));
                yield return PFrames(10);
                var s = UPart.SessionOf(uA);
                bool ran = s != null && s.Steps > 0;
                Check("Present: the session ran", ran, s == null ? "none" : s.Steps + " steps");
                yield return UIn(UKey("Z", "ctrl"));
                yield return PFrames(3);
                Check("Ctrl+Z: the session is cancelled first (no session, the press does nothing more)", UPart.SessionOf(uA) == null && !tool.Pressing, (UPart.SessionOf(uA)?.Mode ?? "none") + " " + tool.Pressing);
                Check("then the entry before is undone", UUndos == undos - 1 && ui.Session.Commands.RedoList.Count == redos + 1 && ui.Session.Commands.RedoList[0].Label == top,
                    (UUndos - undos) + " " + top + " " + UDrape(uTop) + " / " + drapeAfterFirst);
                yield return UIn(UPt(on + new Vector2(0, 50), "up"));
                yield return UIdle();
                Check("the release afterwards makes no entry", UUndos == undos - 1, (UUndos - undos).ToString());
            }
        }
    }

    // the grab's centre particle of the tool's press (the hit's particle)
    static int CentreOf(DrapeTool tool)
    {
        var f = typeof(DrapeTool).GetField("press", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var pr = f?.GetValue(tool);
        var c = pr?.GetType().GetField("Centre");
        return c != null ? (int)c.GetValue(pr) : -1;
    }

    // ------------------------------------------------------------ DD12, DD13, DW14: overlays, keys, the hover

    sealed class DrawLog : IToolDraw
    {
        public int Lines, Markers;
        public void Line(Vector3 a, Vector3 b, Color c) => Lines++;
        public void Marker(Vector3 p, float size, Color c) => Markers++;
        public void Label(Vector3 p, string text) { }
    }

    static IEnumerator Play_U4_Overlays()
    {
        if (!new[] { "DD12", "DD13", "DW14" }.Any(Want)) yield break;
        current = "overlay setup";
        yield return UScene();
        if (uA == null) yield break;
        var ok = new bool[1];
        yield return UCloth(uTop, ok);
        if (!Check("the top is cloth with its field ready", ok[0])) yield break;
        var ui = UUi;
        if (UOpen("DD12", "the overlays"))
        {
            yield return UMode(DrapeTool.ModeFreeze);
            var tool = UTool;
            yield return UIdle();
            ui.ShowResult(ui.Ops.DrapeFreeze(uA, uTop.Part, uTop.Renderer, true, UiContext.User(OpLabels.ClothFreeze)));
            yield return PFrames(2);
            var inst = UPart.Instance(uA, uTop);
            var fr = new bool[inst?.Particles ?? 0];
            UPart.ReadParticles(uA, uTop, null, fr, null);
            int frozen = fr.Count(x => x);
            Check("Present: «Freeze all» froze particles", frozen > 0, frozen.ToString());
            if (Check("Present: a point of the view on the top", UOnGarment(uTop, out var on), uFind))
            {
                yield return PlayModeHarness.WaitRealtime(0.06);
                yield return UIn(UPt(on, "move"));
                yield return PFrames(2);
                var log = new DrawLog();
                tool.Draw(log);
                Check("Draw issues the ring (48), the pointer's cross and a cross per frozen particle, the nearest first, no more than the view draws (" + DrapeOverlay.MaxCrosses + ")",
                    tool.DrawnRing == 48 && tool.DrawnCrosses == Math.Min(frozen, DrapeOverlay.MaxCrosses) && log.Lines == 48 && log.Markers == 1 + tool.DrawnCrosses,
                    "ring " + tool.DrawnRing + ", crosses " + tool.DrawnCrosses + " of " + frozen + ", lines " + log.Lines + ", markers " + log.Markers);
                URender();
                int drew = UTools.LastDrawn;
                Measure("DD12 crosses issued " + tool.DrawnCrosses + " (frozen particles " + frozen + "); lines ToolHost drew " + drew);
                Check("Present: the crosses issued and the lines the view drew: every line issued is drawn (ring + pointer's cross + 3 a cross, at most 4,096)",
                    tool.DrawnCrosses > 0 && drew == 48 + 3 + 3 * tool.DrawnCrosses && drew <= DrapeOverlay.ViewLines, "crosses " + tool.DrawnCrosses + ", lines " + drew);
                // a capture with the tool equals one without
                yield return PCall(new { cmd = "chara.face", key = uA, blink = false });
                yield return PCall(new { cmd = "scene.pause", paused = true });
                yield return PFrames(3);
                var cam = UVp.ViewCamera;
                var with1 = ViewCapture.Render(cam, 512, 288, ViewCapture.None);
                var with2 = ViewCapture.Render(cam, 512, 288, ViewCapture.None);
                Check("two captures with the tool agree (the base of the comparison)", with1 != null && with2 != null && with1.SequenceEqual(with2), with1?.Length + " / " + with2?.Length);
                UTools.End(tool);
                yield return PFrames(3);
                var without = ViewCapture.Render(cam, 512, 288, ViewCapture.None);
                Check("a capture with the tool running equals one without", without != null && with1 != null && without.SequenceEqual(with1), without?.Length + " / " + with1?.Length);
                yield return PCall(new { cmd = "scene.pause", paused = false });
                yield return PCall(new { cmd = "chara.face", key = uA, blink = true });
            }
            ui.ShowResult(ui.Ops.DrapeFreeze(uA, uTop.Part, uTop.Renderer, false, UiContext.User(OpLabels.ClothFreeze)));
        }
        if (UOpen("DD13", "the keys"))
        {
            yield return UMode(DrapeTool.ModeFreeze);
            var tool = UTool;
            float r0 = DrapeToolValues.Radius, s0 = DrapeToolValues.StrokeStrength;
            // the keys whose caps read [ and ] on this keyboard (on JIS the legacy names differ)
            var layout = ui.Keys.Layout;
            string open = new[] { "LeftBracket", "RightBracket", "Backslash" }.First(k => KeyNames.Display(k, layout) == "[");
            string close = new[] { "LeftBracket", "RightBracket", "Backslash" }.First(k => KeyNames.Display(k, layout) == "]");
            Info("keyboard " + layout + ": [ is " + open + ", ] is " + close);
            yield return UIn(UKey(open));
            Check("[ : the size x 0.8", Mathf.Abs(DrapeToolValues.Radius - r0 * 0.8f) < 1e-6f, r0 + " to " + DrapeToolValues.Radius);
            float r1 = DrapeToolValues.Radius;
            yield return UIn(UKey(close));
            Check("] : the size x 1.25", Mathf.Abs(DrapeToolValues.Radius - r1 * 1.25f) < 1e-6f, r1 + " to " + DrapeToolValues.Radius);
            yield return UIn(UKey(open, "shift"));
            Check("Shift + [ : the strength - 0.05", Mathf.Abs(DrapeToolValues.StrokeStrength - (s0 - 0.05f)) < 1e-5f, s0 + " to " + DrapeToolValues.StrokeStrength);
            yield return UIn(UKey(close, "shift"));
            Check("Shift + ] : the strength + 0.05", Mathf.Abs(DrapeToolValues.StrokeStrength - s0) < 1e-5f, DrapeToolValues.StrokeStrength.ToString());
            yield return PFrames(3);
            Check("the panel shows the size", Mathf.Abs((float)UP.Q<HS2Next.UI.Widgets.NumberSlider>("drape-size").Value - DrapeToolValues.Radius * 10) < 1e-3f);
            // the app's letter keys
            ui.Ops.Select(Array.Empty<string>());
            yield return PFrames(2);
            var router = UHost.Router;
            var took = new List<string>();
            var notes = new List<string>();
            int claimedKeys = tool.Claimed;
            foreach (var k in new[] { "W", "E", "R", "Q", "X", "X", "H", "F" })
            {
                int ran = router.Ran;
                yield return UIn(UKey(k));
                // the router notes the tool's keys "Tool [k]" and the app's resolutions "<outcome> [k]"; an action that ran counts in Ran
                var fresh = router.Log.Count > 0 ? new List<string> { router.Log[router.Log.Count - 1] } : new List<string>();
                bool byTool = fresh.Any(n => n.StartsWith("Tool [", StringComparison.Ordinal));
                bool byApp = router.Ran == ran + 1 || fresh.Any(n => n.EndsWith("[" + k + "]", StringComparison.Ordinal) && !n.StartsWith("Tool", StringComparison.Ordinal));
                notes.Add(k + ":" + (router.Ran - ran) + "/" + (fresh.LastOrDefault() ?? "-"));
                if (byTool || !byApp) took.Add(k);
                if (k == "W")
                {
                    yield return PCall(new { cmd = "ui.state" });
                    Check("W reaches the app: the move tool (ui.state)", (string)pLast["tool"] == "move", (string)pLast["tool"]);
                }
            }
            Check("Q W E R X H F reach the app (none taken by the tool), the tool runs on", took.Count == 0 && UTool == tool, string.Join(",", took) + " | " + string.Join("; ", notes));
            yield return UPanelLeft();
        }
        if (UOpen("DW14", "the hover"))
        {
            yield return UMode(DrapeTool.ModeDrag);
            var tool = UTool;
            if (Check("Present: a point of the view on the top", UOnGarment(uTop, out var on), uFind))
            {
                int picks0 = tool.HoverPicks;
                var sw = Stopwatch.StartNew();
                // ui.input takes one event a frame: ten moves a call come a frame apart, faster than the hover's 50 ms
                int frames0 = Time.frameCount;
                for (int i = 0; i < 6; i++)
                    yield return UIn(Enumerable.Range(0, 10).Select(j => UPt(on + new Vector2(j % 2 == 0 ? 1 : -1, 0), "move")).ToArray());
                double sec = sw.Elapsed.TotalSeconds;
                int picks = tool.HoverPicks - picks0, frames = Time.frameCount - frames0;
                Measure("DW14 hover: " + picks + " picks over 60 moves in " + sec.ToString("F2") + " s (" + frames + " frames, " + (sec * 1000 / Math.Max(1, frames)).ToString("F1")
                    + " ms a frame); the last surface pick " + UVp.Picker.LastSurfaceMs.ToString("F2") + " ms");
                Check("at most one pick per 50 ms", picks <= Math.Floor(sec / DrapeTool.HoverSeconds) + 1, picks + " in " + sec.ToString("F2") + " s");
                Check("Present: the hover picked", picks > 0, picks.ToString());
            }
        }
    }

    // ------------------------------------------------------------ DD10: buttons

    /// <summary>A's top's particles as they stand now (a session's while one runs).</summary>
    static Vector3[] UTopNow()
    {
        var x = new Vector3[UPart.Instance(uA, uTop)?.Particles ?? 0];
        UPart.ReadParticles(uA, uTop, x, null, null);
        return x;
    }

    static IEnumerator Play_U5_Buttons()
    {
        if (!Want("DD10")) yield break;
        current = "button setup";
        yield return UScene();
        if (uA == null) yield break;
        var ok = new bool[1];
        yield return UCloth(uTop, ok);
        if (!Check("the top is cloth with its field ready", ok[0])) yield break;
        if (!UOpen("DD10", "the Button mode")) yield break;
        var ui = UUi;
        yield return UMode(DrapeTool.ModeButton);
        yield return UIdle();
        int undos0 = UUndos;
        int Seams() => ClothEdits.DefinitionOf(ui.Ops.ClothBlock(uA).Find(uTop), ui.Model.File?.Res, out _)?.AppliedSeams().Count() ?? -1;
        ClothSeam Last() => ClothEdits.DefinitionOf(ui.Ops.ClothBlock(uA).Find(uTop), ui.Model.File?.Res, out _)?.AppliedSeams().LastOrDefault();
        var filter = new ToolPickFilter { CharactersOnly = true };
        if (!Check("Present: two points of the view on the top", UOnGarment(uTop, out var a), uFind)) yield break;
        // the release on a second point of the top found by the view's pick, 0.15-0.4 from the first (the lead's fixture after the 7.2 trial; a point 40 px
        // below the press lay on her bra, and the release then joined the top's far side)
        var ha = UTools.Pick(UVp.RayAt(a), filter);
        if (!Check("Present: a second point of the view on the top 0.15-0.4 from the first", UOnGarment(uTop, out var b, w => { float dd = (w - ha.Point).magnitude; return dd > 0.15f && dd < 0.4f; }), uFind)) yield break;
        var map = UPart.ParticleOfVertex(uA, uTop);
        float gap = 2f * (UPart.CharaState(uA)?.Instances.FirstOrDefault(i => i.Key.Equals(uTop))?.Values.Thickness ?? float.NaN);
        int s0 = Seams(), undos = UUndos;
        var x0 = UTopNow();
        yield return UIn(UPt(a, "down"), UPt(Vector2.Lerp(a, b, 0.5f), "move"), UPt(b, "move"), UPt(b, "up"));
        yield return UIdle();
        yield return PFrames(2);
        var made = Last();
        var x1 = UTopNow();
        int ia = made != null ? map[made.A] : -1, ib = made != null ? map[made.B] : -1;
        float d0 = ia >= 0 ? (x0[ia] - x0[ib]).magnitude : -1f, d1 = ia >= 0 ? (x1[ia] - x1[ib]).magnitude : -1f;
        var r = UTool.LastResult;
        Measure($"DD10 play: a button between render vertices {made?.A}, {made?.B}: {G(d0)} apart -> {G(d1)} (gap {G(gap)}); steps {r?.Steps} + relax {r?.RelaxSteps}, break {G(made?.Break ?? -1)}");
        Check("a press and a release on the garment (the view's pick): one button that pulls the two points within the gap, one entry «Button»",
              Seams() == s0 + 1 && made != null && made.Kind == ClothSeam.KindFastened && d1 >= 0f && d1 <= gap && UUndos == undos + 1 && UTop == OpLabels.ClothButton,
              "seams " + s0 + " to " + Seams() + ", distance " + G(d0) + " -> " + G(d1) + ", entries " + (UUndos - undos) + " " + UTop);
        // the fastening moved the cloth under the press's point: the right press goes where the button's ends are now (the view's pick there on the top)
        var endsAt = ia >= 0 ? UOn(0.5f * (x1[ia] + x1[ib])) : a;
        var he = UTools.Pick(UVp.RayAt(endsAt), filter);
        Check("Present: the view's pick at the button's ends is the top", he.Hit && UPart.HitOf(he.Renderer, he.Triangle, he.Point, out var hEnds) && hEnds.Key.Equals(uTop), he.Hit ? (he.Renderer ? he.Renderer.name : "?") : "miss");
        yield return UIn(UPt(endsAt, "down", 1), UPt(endsAt, "up", 1));
        yield return PFrames(2);
        Check("a right press near its end removes it, one entry «Button»", Seams() == s0 && UUndos == undos + 2 && UTop == OpLabels.ClothButton, "seams " + Seams() + ", entries " + (UUndos - undos));
        // Shift: two fresh points of the top by the view's pick (the drape changed)
        if (!Check("Present: a point of the view on the top after the fastening", UOnGarment(uTop, out a), uFind)) yield break;
        ha = UTools.Pick(UVp.RayAt(a), filter);
        if (!Check("Present: a second point of the view on the top 0.15-0.4 from it", UOnGarment(uTop, out b, w => { float dd = (w - ha.Point).magnitude; return dd > 0.15f && dd < 0.4f; }), uFind)) yield break;
        var x2 = UTopNow();
        yield return UIn(UPt(a, "down", 0, "shift"), UPt(b, "move"), UPt(b, "up"));
        yield return UIdle();
        yield return PFrames(2);
        made = Last();
        var x3 = UTopNow();
        ia = made != null ? map[made.A] : -1;
        ib = made != null ? map[made.B] : -1;
        float keep = ia >= 0 ? Mathf.Abs((x3[ia] - x3[ib]).magnitude - (x2[ia] - x2[ib]).magnitude) : -1f;
        Check("Shift at the press: a seam that keeps the distance (<= 1e-6)", Seams() == s0 + 1 && made != null && made.Kind == ClothSeam.KindSeam && keep >= 0f && keep <= 1e-6f, "seams " + Seams() + ", change " + G(keep));
        yield return PCall(new { cmd = "undo" });
        yield return PFrames(2);
        // a release where the view's pick is another part of her (the first of a few offsets from the press whose pick is not the top; at the start of the
        // row 40 px below the press lay her bra): nothing, and the status line says why
        var off = a;
        ToolPick ho = null;
        bool notTop = false;
        foreach (var dv in new[] { new Vector2(0, 40), new Vector2(0, 60), new Vector2(0, 80), new Vector2(0, -40), new Vector2(40, 0), new Vector2(-40, 0), new Vector2(0, 120), new Vector2(80, 0), new Vector2(-80, 0) })
        {
            var q = a + dv;
            if (!UVp.Element.worldBound.Contains(q) || UPanel.Pick(q) != UVp.Element) continue;
            var hq = UTools.Pick(UVp.RayAt(q), filter);
            if (!hq.Hit || hq.NodeId != uA || (UPart.HitOf(hq.Renderer, hq.Triangle, hq.Point, out var hh) && hh.Key.Equals(uTop))) continue;
            off = q; ho = hq; notTop = true;
            break;
        }
        string want = ui.L10n.Get(DrapeTool.StatusButtonOff);
        if (Check("Present: a point near the press where the view's pick is another part of her, not the top", notTop, ho != null && ho.Renderer ? ho.Renderer.name + " at " + (off - a) : "none found"))
        {
            int s1 = Seams(), u1 = UUndos;
            yield return UIn(UPt(a, "down"), UPt(off, "move"), UPt(off, "up"));
            yield return PFrames(2);
            string st = UStatus;
            Check("a release where the view's pick is not the garment: no button, no entry, the status line says why", Seams() == s1 && UUndos == u1 && st == want, "seams " + Seams() + ", entries " + (UUndos - u1) + ", status \"" + st + "\"");
        }
        // a click (the press's vertex): the same (the note of the release before is gone first)
        yield return PlayModeHarness.WaitRealtime(DrapeTool.NoteSeconds + 0.2);
        string before = UStatus;
        {
            int s1 = Seams(), u1 = UUndos;
            yield return UIn(UPt(a, "down"), UPt(a, "up"));
            yield return PFrames(2);
            string st = UStatus;
            Check("a click: no button, no entry, the status line says the same (present: the line said something else before)", before != want && Seams() == s1 && UUndos == u1 && st == want,
                  "before \"" + before + "\", after \"" + st + "\"");
        }
        while (UUndos > undos0) { yield return PCall(new { cmd = "undo" }); yield return UIdle(); }
        yield return UMode(DrapeTool.ModeOff);
    }

    // ------------------------------------------------------------ DO7: the layers

    static IEnumerator Play_U6_Layers()
    {
        if (!Want("DO7")) yield break;
        current = "layers setup";
        yield return UScene();
        if (uA == null) yield break;
        var ok = new bool[1];
        yield return UCloth(uTop, ok);
        yield return UCloth(uBottom, ok);
        if (!UOpen("DO7", "the Layers list")) yield break;
        var ui = UUi;
        yield return PFrames(4);
        var list = UP.Q("drape-layers-list");
        if (!Check("Present: two cloth garments in the Layers list", list != null && list.childCount == 2, list?.childCount.ToString())) yield break;
        string first = UP.Q<Label>("drape-layer-0-name").text;
        int undos = UUndos;
        yield return UClick("drape-layer-1-up");
        yield return PFrames(3);
        var block = ui.Ops.ClothBlock(uA);
        int Layer(ClothGarmentKey k)
        {
            var e = block.Find(k);
            var d = ClothEdits.DefinitionOf(e, ui.Model.File?.Res, out _);
            return ClothValues.Part(e.Values, d?.Values, d?.Layer, e.Part).Layer;
        }
        bool topFirst = first.Contains(uTop.Renderer);
        var inner = topFirst ? uBottom : uTop;
        var outer = topFirst ? uTop : uBottom;
        Check("▲ on the second row: it becomes the inner, the layer values follow the order, one entry «Cloth»", Layer(inner) == 0 && Layer(outer) == 1 && UUndos == undos + 1 && UTop == OpLabels.Cloth,
            "inner " + Layer(inner) + ", outer " + Layer(outer) + ", entries " + (UUndos - undos));
        Check("the list shows the new order", UP.Q<Label>("drape-layer-0-name").text.Contains(inner.Renderer), UP.Q<Label>("drape-layer-0-name").text);
        yield return PCall(new { cmd = "undo" });
    }

    // ------------------------------------------------------------ DD8: Push, a visible change (7.2 trial)

    static IEnumerator Play_U7_Push()
    {
        if (!Want("DD8")) yield break;
        current = "push setup";
        yield return UScene();
        if (uA == null) yield break;
        var ok = new bool[1];
        yield return UCloth(uTop, ok);
        if (!Check("the top is cloth with its field ready", ok[0])) yield break;
        if (!UOpen("DD8", "Push: a 1 s press at the panel's size and strength changes the garment visibly (7.2 trial)")) yield break;
        // a clean start (the lead's ruling, 7.2 trial 2): the top's drape reset and nothing frozen, so DD8 does not inherit the earlier groups' gestures
        UUi.ShowResult(UUi.Ops.ClothReset(uA, uTop.Part, uTop.Renderer, UiContext.User(OpLabels.Cloth)));   // the panel's «Reset garment»
        yield return UIdle();
        var inst0 = UPart.Instance(uA, uTop);
        var fx = new Vector3[inst0?.Particles ?? 0];
        var fz = new bool[fx.Length];
        int nf = UPart.ReadParticles(uA, uTop, fx, fz, null), frozen = 0;
        for (int i = 0; i < nf; i++) if (fz[i]) frozen++;
        if (frozen > 0) { UUi.ShowResult(UUi.Ops.DrapeFreeze(uA, uTop.Part, uTop.Renderer, false, UiContext.User(OpLabels.ClothFreeze))); yield return UIdle(); }   // «Thaw all»
        Info($"DD8's start: the top's drape reset; {frozen} frozen particles thawed");
        yield return UField(ok);
        yield return UMode(DrapeTool.ModePush);
        foreach (bool right in new[] { false, true })
        {
            yield return UIdle();
            string how = right ? "right (push in)" : "left (push out)";
            if (!Check("Present: a point of the view on the top (" + how + ")", UOnGarment(uTop, out var on), uFind)) continue;
            var tool = UTool;
            var x0 = UTopNow();
            int undos = UUndos, button = right ? 1 : 0;
            yield return UIn(UPt(on, "down", button));
            int c = CentreOf(tool);
            if (!Check("claimed (" + how + ")", tool.Pressing && c >= 0 && c < x0.Length)) { yield return UIn(UPt(on, "up", button)); continue; }
            int p0 = tool.StrokePoints;
            yield return PlayModeHarness.WaitRealtime(1.0);
            int pts = tool.StrokePoints - p0;
            yield return UIn(UPt(on, "up", button));
            yield return UIdle();
            yield return PFrames(2);
            var x1 = UTopNow();
            var f = UPart.CharaState(uA)?.Field;
            var n = Vector3.zero;
            if (f != null && f.Sample(x0[c], out float d0, out Unity.Mathematics.float3 g) && Unity.Mathematics.math.length(g) > 1e-12f) n = (Vector3)Unity.Mathematics.math.normalize(g);
            float along = Vector3.Dot(x1[c] - x0[c], n);
            Measure($"DD8 play {how}: size {G(DrapeToolValues.Radius)}, strength {G(DrapeToolValues.StrokeStrength)}, {pts} brush points in 1 s; the centre {G(along)} along the normal after the commit; entries {UUndos - undos} {UTop}");
            if (!right)
                Check("a 1 s left press: the centre >= 0.005 outward after the commit; one entry «Push»", along >= 0.005f && UUndos == undos + 1 && UTop == OpLabels.ClothPush, G(along) + ", entries " + (UUndos - undos) + " " + UTop);
            else
                Check("a 1 s right press: the centre >= 0.005 inward after the commit (the depth kept); one entry «Push»", along <= -0.005f && UUndos == undos + 1 && UTop == OpLabels.ClothPush, G(along) + ", entries " + (UUndos - undos) + " " + UTop);
            if (UUndos > undos) { yield return PCall(new { cmd = "undo" }); yield return UIdle(); }
        }
        yield return UMode(DrapeTool.ModeOff);
    }

    // ------------------------------------------------------------ DD16: the owner's case, a character as loaded (7.2 trial 2)

    /// <summary>The bar of DD16's «ready» after «Make cloth» and after the pause (seconds of real time; the lead's ruling: 0.5 s still + a read + the bake + a read).</summary>
    const double ReadyBar = 1.5;

    static IEnumerator Play_U8_Field()
    {
        if (!Want("DD16")) yield break;
        current = "field setup";
        DrapePanel.AutoBake = true;
        try
        {
            // a new scene: BR-Chan added by the UI's op as the character list adds her, nothing of her motion touched
            uA = uB = null;
            yield return PCall(new { cmd = "scene.new" });
            if (!Check("scene.new", POk, Short(pLastText))) yield break;
            var ui = UUi;
            var add = ui.ShowResult(ui.Ops.AddChara(TestTargets.Abs(targets.visual.female), null, null, -1,
                new CardAddOptions { UseCardState = ui.Options.Bool(OptionDefs.AddUseCardState) }, UiContext.User()));
            if (!Check("the UI's add of BR-Chan", add.Ok && add.NewIds.Count > 0, add.Message)) yield break;
            uA = add.NewIds[0];
            var ok = new bool[1];
            yield return PlayModeHarness.WaitUntil(() => URt.FindChara(uA)?.State == RealizationState.Built, 180, ok);
            if (!Check("built", ok[0])) { uA = null; yield break; }
            uTop = WornKey(uA, "clothes:top");
            uBottom = WornKey(uA, "clothes:bottom");
            yield return UPanelLeft();
            yield return PlayModeHarness.WaitRealtime(3.0);   // the look turns to the new view, as a user's would
            yield return PCall(new { cmd = "chara.motion", key = uA });
            var motion = pLast;
            var st0 = ui.Model.Find(uA)?.State as CharaNodeState;
            var an = URt.FindChara(uA).Animation;
            Info($"as loaded: animation {(an && an.Current != null ? an.Current.Name : "none")}, state speed {G(st0?.Anime.Speed ?? -1)}, clock paused {URt.Paused}, physics {motion?["physics"]}, look {motion?["look"]}");
            Check("Present: as loaded her animation plays at speed 1 with the clock running, physics and look on",
                st0 != null && st0.Anime.Speed == 1f && !URt.Paused && motion?.Value<bool?>("physics") == true && motion?.Value<bool?>("look") == true && uTop.Renderer != null);
            if (!UOpen("DD16", "the field line and the tool on a character as loaded, moving, paused (7.2 trial 2)")) yield break;
            string readyText = ui.L10n.Get("drape.field.ready");
            string keys = ui.Keys.ChordText(ActionIds.TimePause);
            string pauseText = ui.L10n.Get(DrapeTool.StatusPause) + (keys.Length > 0 ? " (" + keys + ")" : "");
            Info("the pause key: '" + keys + "'");

            // (i) as loaded: «Make cloth» from the panel
            int row = -1;
            for (int i = 0; i < (UP?.Garments.Count ?? 0); i++) if (UP.Garments[i].Key.Equals(uTop)) row = i;
            if (!Check("Present: the panel lists her top", row >= 0)) yield break;
            yield return UClick("drape-garment-" + row);
            int autos0 = UP.AutoBakes;
            var sw = Stopwatch.StartNew();
            yield return UClick("drape-make");
            yield return UReady(readyText, ok);
            double tMake = sw.Elapsed.TotalSeconds;
            Measure($"DD16 (i) as loaded: «Make cloth» to the field ready and the line «ready» {G(tMake)} s; the panel's own bakes {UP.AutoBakes - autos0}");
            Check("(i) as loaded: the field ready and the line «ready» within " + G(ReadyBar) + " s of «Make cloth»", ok[0] && tMake <= ReadyBar, G(tMake) + " s, " + UPart.DrapeField(uA, true).State + ", '" + UFieldLine + "'");
            yield return UHold("(i)", readyText);
            yield return UClaim("(i)", true);

            // (ii) an animation that moves: Idle_00 at speed 1, the clock running
            yield return PCall(new { cmd = "chara.anime", key = uA, group = 19, category = 0, no = 0, time = 0f, speed = 1f });
            Check("Present: Idle_00 at speed 1", POk, Short(pLastText));
            yield return PlayModeHarness.WaitRealtime(1.0);
            int fc = UP.FieldChanges, bakes = UPart.CharaState(uA)?.BakesScheduled ?? 0;
            string line0 = UFieldLine;
            bool bakeSeen = false;
            var hold = Stopwatch.StartNew();
            while (hold.Elapsed.TotalSeconds < 2.0)
            {
                bakeSeen |= UShown("drape-bake");
                yield return null;
            }
            int dfc = UP.FieldChanges - fc, db = (UPart.CharaState(uA)?.BakesScheduled ?? 0) - bakes;
            Measure($"DD16 (ii) Idle_00 at speed 1: the line '{UFieldLine}', «Bake» shown {bakeSeen}, field bar changes {dfc}, bakes {db} over 2 s; still for {G(UPart.StillFor(uA))} s");
            Check("(ii) it moves: the line asks to stop the motion with the pause key, no «Bake», for 2 s no change and no bake",
                line0 == pauseText && UFieldLine == pauseText && !bakeSeen && dfc == 0 && db == 0, "'" + UFieldLine + "' / '" + pauseText + "', bake " + bakeSeen + ", changes " + dfc + ", bakes " + db);
            yield return UClaim("(ii)", false);

            // (iii) the scene paused mid-Idle_00: the UI bakes the field of the still pose by itself (the panel or the running tool, one bake per still period)
            autos0 = UPart.AutoBakes;
            int panelAutos0 = UP.AutoBakes, toolAutos0 = UTool?.AutoBakes ?? 0;
            sw = Stopwatch.StartNew();
            yield return PCall(new { cmd = "scene.pause", paused = true });
            Check("Present: scene.pause true", POk, Short(pLastText));
            yield return UReady(readyText, ok);
            double tPause = sw.Elapsed.TotalSeconds;
            int autos = UPart.AutoBakes - autos0;
            Measure($"DD16 (iii) paused: the pause to the field ready and the line «ready» {G(tPause)} s; the UI's own bakes {autos} (the panel {UP.AutoBakes - panelAutos0}, the tool {(UTool?.AutoBakes ?? 0) - toolAutos0})");
            Check("(iii) paused: the UI's own bake, the field ready and the line «ready» within " + G(ReadyBar) + " s of the pause", ok[0] && tPause <= ReadyBar && autos == 1,
                G(tPause) + " s, own bakes " + autos + ", " + UPart.DrapeField(uA, true).State + ", '" + UFieldLine + "'");
            yield return UHold("(iii)", readyText);
            yield return UClaim("(iii)", true);

            // (iv) the panel hidden behind the inspector with the tool on: Idle_00 plays again, then the pause; the tool bakes the still pose's field by itself
            yield return UMode(DrapeTool.ModeDrag);
            ui.Shell.ShowPanel("inspector");
            yield return PFrames(3);
            Check("Present: (iv) the panel hidden, the tool on", !UVisible(UP) && UTool != null, "panel visible " + UVisible(UP) + ", tool " + (UTool?.Mode ?? "off"));
            yield return PCall(new { cmd = "scene.pause", paused = false });
            yield return PlayModeHarness.WaitRealtime(1.5);
            string before = UPart.DrapeField(uA, true).State;
            int toolAutos = UTool?.AutoBakes ?? 0, panelAutos = UP.AutoBakes;
            autos0 = UPart.AutoBakes;
            sw = Stopwatch.StartNew();
            yield return PCall(new { cmd = "scene.pause", paused = true });
            yield return UUntil(() => UPart.DrapeField(uA, true).State == "ready", 10, ok);
            double tHidden = sw.Elapsed.TotalSeconds;
            Measure($"DD16 (iv) the panel hidden, the tool on: before the pause the field {before}; the pause to the field ready {G(tHidden)} s; own bakes {UPart.AutoBakes - autos0} (the tool {(UTool?.AutoBakes ?? 0) - toolAutos}, the panel {UP.AutoBakes - panelAutos}); panel visible {UVisible(UP)}");
            Check("(iv) the panel hidden, the tool on: after the pause the field ready within " + G(ReadyBar) + " s with no click (the tool's own bake)",
                before != "ready" && ok[0] && tHidden <= ReadyBar && (UTool?.AutoBakes ?? 0) - toolAutos == 1 && UP.AutoBakes == panelAutos && !UVisible(UP),
                "before " + before + ", " + G(tHidden) + " s, tool " + ((UTool?.AutoBakes ?? 0) - toolAutos) + ", panel " + (UP.AutoBakes - panelAutos) + ", visible " + UVisible(UP));
            yield return UClaim("(iv)", true);
            // (v) a layout rebuild (the panel's region collapsed and opened again) detaches and re-attaches the panel: the tool goes on
            yield return UMode(DrapeTool.ModeDrag);
            var reg = ui.Shell.Regions[ui.Shell.RegionOf(DrapeUiModule.PanelId)];
            bool was = reg.Collapsed;
            ui.Shell.SetCollapsed(reg, !was, false);
            yield return PFrames(2);
            ui.Shell.SetCollapsed(reg, was, false);
            yield return PFrames(3);
            Check("(v) a layout rebuild (the panel's region collapsed and opened again) keeps the drape tool in Drag", UTool != null && UTool.Mode == DrapeTool.ModeDrag,
                "tool " + (UTool?.Mode ?? "off"));
            yield return UMode(DrapeTool.ModeOff);
        }
        finally
        {
            DrapePanel.AutoBake = false;
            uA = uB = null;   // a later group builds its own scene
        }
    }

    static string UFieldLine => (UP?.Q<Label>("drape-field"))?.text;

    static bool UShown(string name)
    {
        var e = UP?.Q(name);
        return e != null && e.style.display.value != DisplayStyle.None;
    }

    /// <summary>Until A's field reads ready and the panel's line says so (by real time; cap 10 s).</summary>
    static IEnumerator UReady(string readyText, bool[] ok) => UUntil(() => UPart.DrapeField(uA, true).State == "ready" && UFieldLine == readyText, 10, ok);

    /// <summary>3 s: the field ready at every read (each editor tick), the line unchanged, the field bar unchanged, no bake; the frames are counted by Time.frameCount.</summary>
    static IEnumerator UHold(string what, string readyText)
    {
        int fc = UP.FieldChanges, bakes = UPart.CharaState(uA)?.BakesScheduled ?? 0, frames = 0, notReady = 0, otherLine = 0, frame0 = Time.frameCount;
        var hold = Stopwatch.StartNew();
        while (hold.Elapsed.TotalSeconds < 3.0)
        {
            if (UPart.DrapeField(uA, true).State != "ready") notReady++;
            if (UFieldLine != readyText) otherLine++;
            yield return null;
        }
        frames = Time.frameCount - frame0;
        int dfc = UP.FieldChanges - fc, db = (UPart.CharaState(uA)?.BakesScheduled ?? 0) - bakes;
        Measure($"DD16 {what} 3 s: {frames} frames, reads not ready {notReady}, reads of another line {otherLine}, field bar changes {dfc}, bakes {db}");
        Check(what + " for 3 s: ready in every frame, the line unchanged, no change of the field bar, no bake", frames > 0 && notReady == 0 && otherLine == 0 && dfc == 0 && db == 0,
            frames + " frames, reads not ready " + notReady + ", reads of another line " + otherLine + ", changes " + dfc + ", bakes " + db);
    }

    /// <summary>The Drag tool (by the panel's mode button) and a press on the top: claimed (then Esc, no entry) or refused with «Pause to drape».</summary>
    static IEnumerator UClaim(string what, bool claimed)
    {
        yield return UMode(DrapeTool.ModeDrag);
        var tool = UTool;
        if (tool == null || !Check("Present: a point of the view on the top " + what, UOnGarment(uTop, out var on), uFind)) yield break;
        int c0 = tool.Claimed, undos = UUndos;
        yield return UIn(UPt(on, "down"));
        yield return PFrames(1);
        bool held = UTools.PressHeld, pressing = tool.Pressing, session = UPart.SessionOf(uA) != null;
        string status = UStatus;
        if (held) yield return UIn(UKey("Escape"));
        yield return UIn(UPt(on, "up"));
        yield return UIdle();
        if (UP == null || !UVisible(UP))
        {
            // a press the tool does not take is a click of the view: it selects her, and the selection brings the inspector forward over the panel in the
            // region they share in this fixture (the panel's own region is the bottom); a hidden panel reads nothing, so it is shown again
            Info(what + ": the panel was hidden after the press; shown again");
            UUi.Shell.ShowPanel(DrapeUiModule.PanelId);
            yield return PFrames(3);
        }
        if (claimed)
            Check(what + " a press on the top is claimed (a session runs; Esc leaves no entry)", held && pressing && session && tool.Claimed == c0 + 1 && UUndos == undos,
                held + " " + pressing + " " + session + " " + (tool.Claimed - c0) + ", entries " + (UUndos - undos) + ", status '" + status + "'");
        else
            Check(what + " a press on the top is refused, the status line says to stop the motion", !held && tool.Claimed == c0 && status == UUi.L10n.Get(DrapeTool.StatusPause),
                held + " " + (tool.Claimed - c0) + " '" + status + "'");
    }
}
