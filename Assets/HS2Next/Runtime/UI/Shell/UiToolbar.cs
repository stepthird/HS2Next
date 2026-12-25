// The toolbar and the status bar. Toolbar, left to right: File menu · Undo /
// Redo (labels "Undo <entry>", history drop-down) · Add menu · tools Select / Move / Rotate / Scale · space · pivot ·
// snap · camera menu (reset, frame, the field of view: widen / narrow / reset, slots, active camera / free camera) ·
// view menu (toggles, panels) · language · help. Every button runs an action of the registry (one behaviour for
// keys, menus, toolbar and ui.action); buttons are named "tb-<action id>" for ui.query. An action button's tooltip is its
// label with the action's chords of the key map in use, "Label (Chord)", or the label alone when the action is unbound
// (7.4a); it follows a language switch and a key-map change at once, also for the "tb-<action id>" buttons other modules
// put on the toolbar later (re-bound by Refresh). Status bar: selection summary, the latest finding ≥ warning (click
// shows the findings, whose last entry opens the «Messages» panel), dirty mark and file name, FPS / frame ms (option
// view.fps).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Scenes;
using HS2Next.UI.Core;
using HS2Next.UI.Viewport;
using HS2Next.UI.Widgets;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI
{
    public sealed class UiToolbar
    {
        readonly UiContext ctx;
        public VisualElement Element { get; }
        readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>(StringComparer.Ordinal);
        Button undo, redo;
        float nextTick;

        /// <summary>The playback group (Phase 3.6 package K).</summary>
        public UiPlayback Playback { get; }

        /// <summary>The File ▸ Recent submenu (package C's scene files set it); null = the row is disabled.</summary>
        public static Func<List<MenuItem>> RecentItems;

        public UiToolbar(UiContext ctx)
        {
            this.ctx = ctx;
            Element = new VisualElement { name = "toolbar" };
            Element.AddToClassList("hs-toolbar");
            Menu("tb-file", "toolbar.file", FileMenu);
            Sep();
            undo = Act(ActionIds.Undo, "↶");
            redo = Act(ActionIds.Redo, "↷");
            Menu("tb-history", "toolbar.history", HistoryMenu, "▾");
            Sep();
            Menu("tb-add", "toolbar.add", AddMenu);
            Sep();
            Act(ActionIds.ToolSelect, "⬚");
            Act(ActionIds.ToolMove, "✥");
            Act(ActionIds.ToolRotate, "⟳");
            Act(ActionIds.ToolScale, "⤢");
            Act(ActionIds.ToolSpace, null);
            Act(ActionIds.ToolPivot, null);
            Act(ActionIds.ToolSnapToggle, null);
            Sep();
            Menu("tb-camera", "toolbar.camera", CameraMenu);
            Act(ActionIds.CaptureScreenshot, "◉"); Act(ActionIds.CaptureDialog, "▾");   // Phase 3.6 package C: screenshot (F11) and its dialog (Shift+F11)
            Playback = new UiPlayback(ctx, Element);   // Phase 3.6 package K: Pause / Resume, Step, scene time (UiPlayback.cs)
            Menu("tb-view", "toolbar.view", ViewMenu);
            var sp = new VisualElement();
            sp.AddToClassList("hs-toolbar__spacer");
            Element.Add(sp);
            Menu("tb-language", "toolbar.language", LanguageMenu);
            Menu("tb-help", "toolbar.help", HelpMenu);
            ctx.HistoryChanged += _ => Refresh();
            ctx.ViewStateChanged += _ => Refresh();
            ctx.SelectionChanged += _ => Refresh();
            if (ctx.Keys != null) ctx.Keys.Changed += OnKeymapChanged;
            Refresh();
        }

        // ---------------- tooltips with the chords (7.4a)

        /// <summary>The bound action tooltips of the toolbar's direct children (element → its binding).</summary>
        readonly Dictionary<VisualElement, LocBinding> tips = new Dictionary<VisualElement, LocBinding>();

        /// <summary>"Label (Chord)" with the action's chords in the key map in use, or the label when the action has none.</summary>
        public static string TooltipText(UiContext ctx, string label, string actionId)
        {
            string keys = ctx?.Keys?.ChordText(actionId) ?? "";
            return keys.Length == 0 ? label : L10n.Format("toolbar.tooltipChord", label, keys);
        }

        /// <summary>Binds an element's tooltip to an action: its localised label and its chords (see <see cref="TooltipText"/>),
        /// re-written on a language switch (the binding) and on a key-map change (the toolbar's Keys.Changed).</summary>
        public static LocBinding ActionTooltip(UiContext ctx, VisualElement el, string actionId)
        {
            var b = new LocBinding(ActionIds.LabelKey(actionId)) { Apply = (e, t) => e.tooltip = TooltipText(ctx, t, actionId), Target = new WeakReference<VisualElement>(el) };
            el.SetBinding("tooltip", b);   // the property Loc.Tooltip binds: this binding replaces a label-only one
            b.Write(el);
            return b;
        }

        /// <summary>Binds the tooltip of every direct "tb-&lt;manifest action id&gt;" button not bound yet (undo and redo write their own).</summary>
        void BindTooltips()
        {
            foreach (var el in Element.Children())
            {
                if (!(el is Button) || tips.ContainsKey(el) || el.name == null || !el.name.StartsWith("tb-", StringComparison.Ordinal)) continue;
                string id = el.name.Substring(3);
                if (id == ActionIds.Undo || id == ActionIds.Redo || !ActionManifest.Contains(id)) continue;
                tips[el] = ActionTooltip(ctx, el, id);
            }
        }

        void OnKeymapChanged()
        {
            foreach (var kv in tips) kv.Value.Write(kv.Key);
            Refresh();
        }

        void Sep()
        {
            var s = new VisualElement();
            s.AddToClassList("hs-toolbar__sep");
            Element.Add(s);
        }

        Button Act(string id, string glyph)
        {
            var b = new Button(() => ctx.Registry.Run(id, "toolbar")) { name = "tb-" + id };
            b.AddToClassList("hs-toolbar__button");
            // the tooltip: undo / redo write theirs in Refresh ("Undo <entry> (Ctrl+Z)"); every other action button is bound by BindTooltips
            if (glyph != null) b.text = glyph;
            else Loc.Bind(b, ActionIds.LabelKey(id));
            buttons[id] = b;
            Element.Add(b);
            return b;
        }

        void Menu(string name, string labelKey, Func<List<MenuItem>> items, string glyph = null)
        {
            Button b = null;
            b = new Button(() => ctx.Shell.Menus.Show(items(), b, null, name + "-menu")) { name = name };
            b.AddToClassList("hs-toolbar__button");
            if (glyph != null) { b.text = glyph; Loc.Tooltip(b, labelKey); }
            else Loc.Bind(b, labelKey);
            Element.Add(b);
        }

        /// <summary>A menu row for an action (label, chord text, checked state, availability).</summary>
        public MenuItem Item(string id, IReadOnlyDictionary<string, object> args = null, string text = null)
        {
            ctx.Registry.Actions.TryGet(id, out var d);
            return new MenuItem
            {
                Id = id,
                Text = text ?? ctx.L10n.Get(ActionIds.LabelKey(id)),
                Shortcut = ctx.Keys.ChordText(id),
                Checked = d?.IsChecked?.Invoke() ?? false,
                Disabled = d == null || !d.Available,
                Run = () => ctx.Registry.Run(id, "menu", args),
            };
        }

        /// <summary>The row of view.physics (the View menu and the viewport's menu): checked while a selected character's physics is on, unavailable
        /// without a built character in the selection, with its one-line tooltip.</summary>
        public MenuItem PhysicsItem()
        {
            var it = Item(ActionIds.ViewPhysics);
            it.Tooltip = ctx.L10n.Get("tooltip.view.physics");
            return it;
        }

        List<MenuItem> FileMenu() => new List<MenuItem>
        {
            Item(ActionIds.FileNew), Item(ActionIds.FileOpen), Item(ActionIds.FileSave), Item(ActionIds.FileSaveAs), Item(ActionIds.FileImport),
            Recent(),
            MenuItem.Sep(), Item(ActionIds.FileOptions), Item(ActionIds.FileSetupGuide), MenuItem.Sep(), Item(ActionIds.AppQuit),
        };

        MenuItem Recent()
        {
            List<MenuItem> items = null;
            try { items = RecentItems?.Invoke(); }
            catch (Exception e) { Debug.LogWarning("[ui] recent files: " + e.Message); }
            return new MenuItem { Id = "file-recent", Text = ctx.L10n.Get("files.recent"), Submenu = items ?? new List<MenuItem>(), Disabled = items == null || items.Count == 0 };
        }

        List<MenuItem> AddMenu()
        {
            var light = new List<MenuItem>();
            var db = ctx.App.Db;
            if (db != null)
            {
                try
                {
                    foreach (var row in db.Lights.Enumerate())
                    {
                        string r = row.Key.ToString();
                        light.Add(new MenuItem { Id = "light-" + r, Text = row.Name, Run = () => ctx.Registry.Run(ActionIds.AddLight, "menu", new Dictionary<string, object> { ["ref"] = r }) });
                    }
                }
                catch (Exception) { }
            }
            var addLight = Item(ActionIds.AddLight);
            if (light.Count > 0) addLight.Submenu = light;
            var route = Item(ActionIds.AddRoute);   // Phase 3.6: routes are in (the 3.5 placeholder kept the item disabled)
            return new List<MenuItem> { Item(ActionIds.AddFemale), Item(ActionIds.AddMale), Item(ActionIds.AddItem), addLight, Item(ActionIds.AddCamera), Item(ActionIds.AddCameraFromView), Item(ActionIds.AddFolder), route };
        }

        List<MenuItem> HistoryMenu()
        {
            var l = new List<MenuItem>();
            var bus = ctx.Session.Commands;
            var undoList = bus.UndoList;
            var redoList = bus.RedoList;
            for (int i = redoList.Count - 1; i >= 0; i--)
            {
                int steps = i + 1;
                l.Add(new MenuItem { Id = "redo-" + i, Text = "↷ " + redoList[i].Label, Run = () => { for (int k = 0; k < steps; k++) ctx.Registry.Run(ActionIds.Redo, "history"); } });
            }
            // an undo row goes to the state right after its entry, as in the history panel: row 0 is the current state
            for (int i = 0; i < undoList.Count && i < 30; i++)
            {
                int steps = i;
                l.Add(new MenuItem { Id = "undo-" + i, Text = undoList[i].Label, Checked = i == 0, Run = () => { for (int k = 0; k < steps; k++) ctx.Registry.Run(ActionIds.Undo, "history"); } });
            }
            if (undoList.Count > 0)
                l.Add(new MenuItem { Id = "origin", Text = ctx.L10n.Get("history.origin"), Run = () => { int n = ctx.Session.Commands.UndoList.Count; for (int k = 0; k < n; k++) ctx.Registry.Run(ActionIds.Undo, "history"); } });
            if (l.Count == 0) l.Add(new MenuItem { Id = "empty", Text = ctx.L10n.Get("history.empty"), Disabled = true });
            return l;
        }

        List<MenuItem> CameraMenu()
        {
            var slots = new List<MenuItem>();
            for (int i = 0; i < 10; i++) slots.Add(Item(ActionIds.CameraSlotLoad(i)));
            var saves = new List<MenuItem>();
            for (int i = 0; i < 10; i++) saves.Add(Item(ActionIds.CameraSlotSave(i)));
            // the camera in use is checked (v0.3 trial 2)
            string active = ctx.Runtime?.GetPart<HS2Next.Scenes.Runtime.SceneViewCamera>()?.ActiveCameraId;
            var cams = new List<MenuItem> { new MenuItem { Id = "free", Text = ctx.L10n.Get("camera.free"), Checked = active == null, Run = () => ctx.Registry.Run(ActionIds.CameraRelease, "menu") } };
            foreach (var n in ctx.Model.PreOrder())
            {
                if (n.Kind != NodeKind.Camera) continue;
                string id = n.Id;
                cams.Add(new MenuItem { Id = "cam-" + id, Text = n.Label, Checked = id == active, Run = () => ctx.ShowResult(ctx.Ops.SetActiveCamera(id, UiContext.User())) });
            }
            return new List<MenuItem>
            {
                Item(ActionIds.CameraReset), Item(ActionIds.CameraFrame), Item(ActionIds.CameraResetAngles),
                // the field of view of the current view (the free camera, or the camera looked through: one entry "Camera");
                // the rows show the keys of the key map, which change the free camera only
                MenuItem.Sep(), FovItem(ActionIds.CameraFovUp, ViewFov.MenuStep), FovItem(ActionIds.CameraFovDown, -ViewFov.MenuStep), FovItem(ActionIds.CameraFovReset, 0),
                MenuItem.Sep(),
                new MenuItem { Id = "slots", Text = ctx.L10n.Get("camera.slots"), Submenu = slots },
                new MenuItem { Id = "slotsSave", Text = ctx.L10n.Get("camera.slotsSave"), Submenu = saves },
                new MenuItem { Id = "active", Text = ctx.L10n.Get("camera.active"), Submenu = cams },
                MenuItem.Sep(), Item(ActionIds.AddCameraFromView), Item(ActionIds.CameraLookThrough),
            };
        }

        /// <summary>A Camera menu row for a field-of-view action: one step of <paramref name="step"/> degrees (0 = reset to 23)
        /// on the current view; the held actions do nothing from a menu.</summary>
        MenuItem FovItem(string id, float step)
        {
            var it = Item(id);
            it.Disabled = false;
            it.Run = () => { if (step == 0) ViewFov.Reset(ctx); else ViewFov.Step(ctx, step); };
            return it;
        }

        List<MenuItem> ViewMenu() => new List<MenuItem>
        {
            Item(ActionIds.ViewGizmos), Item(ActionIds.ViewPlanes), Item(ActionIds.ViewCentre), Item(ActionIds.ViewPivotMarker),
            Item(ActionIds.ViewGimmickIcons), Item(ActionIds.ViewLightHelpers), Item(ActionIds.ViewCameraIcons), Item(ActionIds.ViewKinematicHandles),
            PhysicsItem(),   // 7.4a: the physics of the selected characters
            MenuItem.Sep(), Item(ActionIds.ViewPanels), Item(ActionIds.TimelinePanel), Item(ActionIds.ConstraintsPanel), Item(ActionIds.WetPanel), Item(ActionIds.RagdollPanel), Item(ActionIds.BakePanel), Item(ActionIds.CutPanel), Item(ActionIds.ScriptsPanel), Item(ActionIds.DrapePanel), Item(ActionIds.ChainsPanel), Item(ActionIds.MessagesPanel), Item(ActionIds.ViewFps), Item(ActionIds.UiResetLayout),
        };

        List<MenuItem> LanguageMenu()
        {
            var l = new List<MenuItem>();
            foreach (var lang in new[] { L10nTable.En, L10nTable.Ja, L10nTable.ZhHans })
            {
                string code = lang;
                l.Add(new MenuItem { Id = "lang-" + code, Text = ctx.L10n.Get("lang." + code), Checked = ctx.L10n.Language == code, Run = () => ctx.Registry.Run(ActionIds.UiLanguage, "menu", new Dictionary<string, object> { ["language"] = code }) });
            }
            return l;
        }

        List<MenuItem> HelpMenu() => new List<MenuItem> { Item(ActionIds.HelpKeys), Item(ActionIds.HelpCheckUpdates), Item(ActionIds.HelpAbout) };

        public void Refresh()
        {
            var bus = ctx.Session.Commands;
            string ul = null, rl = null;
            if (bus.CanUndo) { var u = bus.UndoList; if (u.Count > 0) ul = u[0].Label; }
            if (bus.CanRedo) { var r = bus.RedoList; if (r.Count > 0) rl = r[0].Label; }
            undo.SetEnabled(bus.CanUndo);
            redo.SetEnabled(bus.CanRedo);
            undo.tooltip = TooltipText(ctx, ul != null ? ctx.L10n.Format("toolbar.undoLabel", ul) : ctx.L10n.Get("action.edit.undo"), ActionIds.Undo);
            redo.tooltip = TooltipText(ctx, rl != null ? ctx.L10n.Format("toolbar.redoLabel", rl) : ctx.L10n.Get("action.edit.redo"), ActionIds.Redo);
            BindTooltips();
            foreach (var kv in buttons)
            {
                if (!ctx.Registry.Actions.TryGet(kv.Key, out var d)) { kv.Value.SetEnabled(false); continue; }
                if (kv.Key != ActionIds.Undo && kv.Key != ActionIds.Redo) kv.Value.SetEnabled(d.Available);
                kv.Value.EnableInClassList("hs-toolbar__button--on", d.IsChecked?.Invoke() ?? false);
            }
            if (buttons.TryGetValue(ActionIds.ToolSpace, out var sb)) sb.text = ctx.L10n.Get("space." + ctx.Space.ToString().ToLowerInvariant());
            if (buttons.TryGetValue(ActionIds.ToolPivot, out var pb)) pb.text = ctx.L10n.Get("pivot." + (ctx.Pivot == GizmoPivot.Individual ? "individual" : "centre"));
        }

        public void Tick()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 0.5f;
            Refresh();
        }
    }

    public sealed class UiStatusBar
    {
        readonly UiContext ctx;
        public VisualElement Element { get; }
        public readonly Label Selection, Finding, Hint, File, Fps;
        float next;
        float fpsAccum;
        int fpsFrames;
        float fpsShown, msShown;

        public UiStatusBar(UiContext ctx)
        {
            this.ctx = ctx;
            Element = new VisualElement { name = "statusbar" };
            Element.AddToClassList("hs-statusbar");
            Selection = Item("status-selection");
            Finding = Item("status-finding");
            Finding.AddToClassList("hs-statusbar__finding");
            Finding.RegisterCallback<PointerDownEvent>(_ => ShowFindings());
            Hint = Item("status-tool-hint");   // Phase 6.6: what the running viewport tool asks for
            Hint.style.display = DisplayStyle.None;
            var sp = new VisualElement();
            sp.AddToClassList("hs-statusbar__spacer");
            Element.Add(sp);
            UiPlayback.StatusItem(ctx, Element);   // Phase 3.6 package K: "Paused"
            File = Item("status-file");
            Fps = Item("status-fps");
            ctx.SelectionChanged += _ => Refresh();
            ctx.FindingAdded += _ => Refresh();
            ctx.SceneLoaded += _ => Refresh();
            ctx.SceneCleared += Refresh;
            Refresh();
        }

        Label Item(string name)
        {
            var l = new Label { name = name };
            l.AddToClassList("hs-statusbar__item");
            Element.Add(l);
            return l;
        }

        public void Refresh()
        {
            var sel = ctx.Selection;
            if (sel.Count == 0) Selection.text = ctx.L10n.Get("status.noSelection");
            else
            {
                var p = ctx.Model.Find(sel.Primary);
                Selection.text = ctx.L10n.Format("status.selection", sel.Count, p != null ? p.Label : sel.Primary);
            }
            SceneFinding last = null;
            foreach (var f in ctx.Findings) if (f.Severity >= HS2Next.Save.FindingSeverity.Warning) last = f;
            Finding.text = last != null ? "⚠ " + last.Code + ": " + Trim(last.Message, 80) : "";
            var bus = ctx.Session.Commands;
            string name = ctx.CurrentFile != null ? System.IO.Path.GetFileName(ctx.CurrentFile) : ctx.L10n.Get("status.untitled");
            File.text = (bus.IsDirty ? "● " : "") + name;
            string hint = ctx.Tools.HintText;
            Hint.text = hint ?? "";
            Hint.style.display = hint != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static string Trim(string s, int n) => s == null ? "" : s.Length <= n ? s : s.Substring(0, n) + "…";

        void ShowFindings()
        {
            var items = new List<MenuItem>();
            foreach (var f in ctx.Findings.Reverse().Take(30))
                items.Add(new MenuItem { Id = "finding-" + f.Code, Text = f.Severity + " " + f.Code + (f.NodeId != null ? " (" + f.NodeId + ")" : "") + ": " + Trim(f.Message, 100), Disabled = f.NodeId == null, Run = () => { if (f.NodeId != null && ctx.Model.Find(f.NodeId) != null) ctx.Ops.Select(new[] { f.NodeId }); } });
            if (items.Count == 0) items.Add(new MenuItem { Id = "none", Text = ctx.L10n.Get("status.noFindings"), Disabled = true });
            // 7.4a: the «Messages» panel holds the findings uncut and the toasts
            items.Add(MenuItem.Sep());
            items.Add(new MenuItem { Id = "messages", Text = ctx.L10n.Get("status.allMessages"), Run = () => HS2Next.UI.Panels.MessagesUiModule.ShowPanel(ctx) });
            ctx.Shell.Menus.Show(items, Finding, null, "findings-menu");
        }

        public void Tick()
        {
            fpsAccum += Time.unscaledDeltaTime;
            fpsFrames++;
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            if (fpsFrames > 0 && fpsAccum > 0) { fpsShown = fpsFrames / fpsAccum; msShown = fpsAccum * 1000f / fpsFrames; }
            fpsAccum = 0; fpsFrames = 0;
            Fps.style.display = ctx.Options.Bool(OptionDefs.ViewFps) ? DisplayStyle.Flex : DisplayStyle.None;
            Fps.text = fpsShown.ToString("0") + " fps  " + msShown.ToString("0.0") + " ms";
            Refresh();
        }

        public float FpsValue => fpsShown;
    }
}
