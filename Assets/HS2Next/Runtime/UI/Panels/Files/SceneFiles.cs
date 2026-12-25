// Scene file flows (U4, U17, U18, U28): New (Ctrl+N), Open (the in-app scene browser), Save
// (Ctrl+S: overwrite the current file; untitled → Save As, or in the hs2studio preset straight to the timestamped name),
// Save As (Ctrl+Shift+S: file name prompt, default yyyy_MMdd_HHmm_ss, plus the manifest title; overwrite confirmation),
// Import scene (merge, one entry), recent files (recent.json, 8), quit (window close, Alt+F4, File ▸ Quit) — every one
// that would lose changes asks first (Save / Don't save / Cancel). Esc never quits. Every document change goes through
// StudioOps (NewScene, LoadScene, SaveScene, ImportScene, SetTitle).
using System;
using System.Collections.Generic;
using System.IO;
using HS2Next.Save;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Core;
using HS2Next.UI.Widgets;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public sealed class SceneFiles
    {
        readonly UiContext ctx;
        bool quitConfirmed, prompting;
        bool pendingSave, pendingAs;
        Action<bool> pendingDone;
        /// <summary>True while NewNow / LoadNow replace the scene (they set the current file themselves).</summary>
        bool own;

        /// <summary>The file the scene was loaded from / last saved to (null = untitled).</summary>
        public string CurrentPath { get => currentPath; private set { currentPath = value; ctx.CurrentFile = value; } }
        string currentPath;
        public RecentFiles Recent { get; }
        /// <summary>The last operation's outcome for tests ("saved", "loaded", "imported", "new", "cancelled", "failed: …").</summary>
        public string LastOutcome { get; private set; }
        public event Action Changed;
        public static SceneFiles Current { get; private set; }

        public string SceneDir => ctx.App.Paths?.SceneDir;
        public bool IsDirty => ctx.Session.Commands.IsDirty;
        public string DisplayName => CurrentPath == null ? L10n.Get("files.untitled") : Path.GetFileNameWithoutExtension(CurrentPath);

        public SceneFiles(UiContext ctx)
        {
            this.ctx = ctx;
            Current = this;
            Recent = RecentFiles.Load(Path.Combine(ctx.Options.ConfigDir, "recent.json"), Math.Max(0, ctx.Options.Int(OptionDefs.RecentCount)));
            ctx.Options.Changed += k => { if (k == OptionDefs.RecentCount) Recent.Max = Math.Max(0, ctx.Options.Int(k)); };
            if (!Application.isBatchMode) Application.wantsToQuit += WantsToQuit;
            ctx.SceneLoaded += OnSceneLoaded;
            ctx.SceneCleared += CancelPendingSave;
        }

        internal void Dispose()
        {
            Application.wantsToQuit -= WantsToQuit;
            ctx.SceneLoaded -= OnSceneLoaded;
            ctx.SceneCleared -= CancelPendingSave;
            CancelPendingSave();
            if (Current == this) Current = null;
        }

        /// <summary>A scene replaced outside the File menu (bridge or plugin scene.load / scene.new): a load from a file
        /// makes that file current; a new scene, a load from bytes and a bind leave the scene untitled.</summary>
        void OnSceneLoaded(HS2Next.Scenes.SceneLoadedArgs a)
        {
            if (own) return;
            string p = null;
            if (!a.IsNew && a.Path != null)
            {
                try { p = Path.GetFullPath(a.Path); }
                catch (Exception) { }
            }
            CurrentPath = p;
            UiContext.Guard(Changed);
        }

        void Done(string outcome)
        {
            LastOutcome = outcome;
            UiContext.Guard(Changed);
        }

        // ------------------------------------------------------------------ the unsaved-changes prompt

        /// <summary>Runs <paramref name="then"/> when the scene has no unsaved changes, or after Save / Don't save; Cancel drops it.</summary>
        public void IfSaved(Action then, string reasonKey = "dialog.unsaved.message")
        {
            if (!IsDirty || ctx.Dialogs == null) { then(); return; }
            var spec = new DialogSpec { Id = "unsaved", Title = L10n.Get("dialog.unsaved.title"), Message = L10n.Format(reasonKey, DisplayName) };
            spec.Buttons.Add(DialogButton.Of("save", "dialog.save", isDefault: true));
            spec.Buttons.Add(DialogButton.Of("discard", "dialog.dontSave"));
            spec.Buttons.Add(DialogButton.Cancel());
            prompting = true;
            ctx.Dialogs.Show(spec, id =>
            {
                prompting = false;
                if (id == "save") Save(ok => { if (ok) then(); });
                else if (id == "discard") then();
                else Done("cancelled");
            });
        }

        // ------------------------------------------------------------------ new / open / import

        public void New() => IfSaved(() => NewNow());

        public OpResult NewNow()
        {
            OpResult r;
            own = true;
            try { r = ctx.ShowResult(ctx.Ops.NewScene()); }
            finally { own = false; }
            CurrentPath = null;
            Done("new");
            return r;
        }

        /// <summary>Opens the scene browser (File ▸ Open…; also Import with <paramref name="import"/>).</summary>
        public void Open(bool import = false) => SceneBrowser.Show(ctx, this, import);

        /// <summary>Loads a scene file (asks about unsaved changes first).</summary>
        public void Load(string path) => IfSaved(() => LoadNow(path));

        public OpResult LoadNow(string path)
        {
            OpResult r;
            own = true;
            try { r = ctx.Ops.LoadScene(path); }
            finally { own = false; }
            if (!r.Ok) { ctx.ShowResult(r); Recent.Remove(path); Done("failed: " + r.Message); return r; }
            CurrentPath = path;
            Recent.Touch(path);
            var lr = r.Value as LoadResult<SceneContainer>;
            int warn = 0;
            if (lr?.Findings != null) foreach (var f in lr.Findings) if (f.Severity >= FindingSeverity.Warning) warn++;
            ctx.Toasts?.Show(warn > 0 ? L10n.Format("files.loadedWithFindings", DisplayName, warn) : L10n.Format("files.loaded", DisplayName), warn > 0 ? ToastKind.Warning : ToastKind.Success);
            Done("loaded");
            return r;
        }

        /// <summary>Import scene (U28): the file's nodes added at the root with new ids, one entry, the imported top nodes selected.</summary>
        public OpResult Import(string path)
        {
            var r = ctx.ShowResult(ctx.Ops.ImportScene(path, UiContext.User()));
            if (r != null && r.Ok)
            {
                ctx.Toasts?.Show(L10n.Format("files.imported", Path.GetFileNameWithoutExtension(path), r.NewIds.Count), ToastKind.Success);
                Done("imported");
            }
            else Done("failed: " + r?.Message);
            return r;
        }

        // ------------------------------------------------------------------ save

        bool Hs2Preset => ctx.Keys?.PresetName == Keymap.Hs2StudioPreset;

        // A drag may leave a preview in the model for many frames. Resume on the UI tick,
        // outside transaction callbacks. Never transfer a queued request to another scene.
        bool DeferSave(bool asNew, Action<bool> done)
        {
            if (!pendingSave && ctx.Session.Commands.ActiveTransaction == null) return false;
            bool first = !pendingSave;
            pendingSave = true;
            pendingAs |= asNew;
            pendingDone += done;
            if (first)
            {
                Done("pending");
                ctx.Toasts?.Show(L10n.Get("files.savePending"), ToastKind.Info);
            }
            return true;
        }

        void CancelPendingSave()
        {
            if (!pendingSave) return;
            var done = pendingDone;
            pendingDone = null;
            pendingSave = pendingAs = false;
            Done("cancelled");
            done?.Invoke(false);
        }

        internal void FlushPendingSave()
        {
            if (!pendingSave || ctx.Session.Commands.ActiveTransaction != null || ctx.Dialogs?.IsModalOpen == true) return;
            var done = pendingDone;
            bool asNew = pendingAs;
            pendingDone = null;
            pendingSave = pendingAs = false;
            if (asNew) SaveAs(done); else Save(done);
        }

        /// <summary>Save (Ctrl+S): overwrite the current file; untitled → Save As (hs2studio: the timestamped name at once, U4 / U17).</summary>
        public void Save(Action<bool> done = null)
        {
            if (DeferSave(false, done)) return;
            if (CurrentPath != null) { bool ok0 = SaveTo(CurrentPath, null, SaveCollision.Replace); done?.Invoke(ok0); return; }
            if (Hs2Preset)
            {
                string p = SceneLibrary.ResolveSaveName(SceneDir, SceneLibrary.DefaultName(DateTime.Now), out var why, out int extra);
                bool ok1 = p == null ? FailName(why, extra) : SaveTo(p, null, SaveCollision.Number);
                done?.Invoke(ok1);
                return;
            }
            SaveAs(done);
        }

        /// <summary>Save As (Ctrl+Shift+S): name and title prompt under &lt;UserData&gt;/scene, overwrite confirmation.</summary>
        public void SaveAs(Action<bool> done = null)
        {
            if (DeferSave(true, done)) return;
            if (ctx.Dialogs == null) { done?.Invoke(false); return; }
            var box = new VisualElement { name = "save-as" };
            box.AddToClassList("hs-form");
            PanelKit.Style(box);   // hs-form / hs-form__problem are the browsers' sheet's (before 73f they applied only after a drag)
            var nameField = new TextField { name = "save-as-name", value = CurrentPath != null ? Path.GetFileNameWithoutExtension(CurrentPath) : SceneLibrary.DefaultName(DateTime.Now) };
            Loc.Bind(nameField, "files.fileName", (e, t) => ((TextField)e).label = t);
            var titleField = new TextField { name = "save-as-title", value = ctx.Model.Title ?? "" };
            Loc.Bind(titleField, "files.title", (e, t) => ((TextField)e).label = t);
            var problem = new Label { name = "save-as-problem" };
            problem.AddToClassList("hs-form__problem");
            box.Add(nameField);
            box.Add(titleField);
            box.Add(problem);
            var spec = new DialogSpec { Id = "saveAs", Title = L10n.Get("action.file.saveAs"), Content = box };
            spec.Buttons.Add(DialogButton.Of("save", "dialog.save", isDefault: true));
            spec.Buttons.Add(DialogButton.Cancel());
            string target = null;
            spec.CanClose = id =>
            {
                if (id != "save") return true;
                target = SceneLibrary.ResolveSaveName(SceneDir, nameField.value, out var why, out int extra);
                if (target == null) { problem.text = NameProblem(why, extra); return false; }
                return true;
            };
            ctx.Dialogs.Show(spec, id =>
            {
                if (id != "save" || target == null) { Done("cancelled"); done?.Invoke(false); return; }
                string title = titleField.value ?? "";
                if (File.Exists(target))
                    ctx.Dialogs.Confirm("dialog.overwrite.title", "dialog.overwrite.message", ok =>
                    {
                        if (ok) { bool ok2 = SaveTo(target, title, SaveCollision.Replace); done?.Invoke(ok2); }
                        else { Done("cancelled"); done?.Invoke(false); }
                    }, Path.GetFileName(target));
                else { bool ok3 = SaveTo(target, title); done?.Invoke(ok3); }
            });
        }

        static string NameProblem(string why, int extra) => extra > 0
            ? L10n.Format("files.badName.pathLength", extra) : L10n.Get("files.badName." + why);

        bool FailName(string why, int extra)
        {
            string message = NameProblem(why, extra);
            ctx.Toasts?.Show(message, ToastKind.Error);
            Done("failed: " + message);
            return false;
        }

        /// <summary>Writes a new scene without replacing a file that appeared in the meantime.</summary>
        public bool SaveTo(string fullPath, string title) => SaveTo(fullPath, title, SaveCollision.Refuse);

        internal bool SaveTo(string fullPath, string title, SaveCollision collision)
        {
            if (ctx.Session.Commands.ActiveTransaction != null) { Done("busy"); return false; }
            int excess = SceneContainer.SavePathExcess(fullPath);
            if (excess > 0) return FailName("pathLength", excess);
            if (title != null && !string.Equals(title, ctx.Model.Title ?? "", StringComparison.Ordinal))
                ctx.ShowResult(ctx.Ops.SetTitle(title, UiContext.User()));
            try { Directory.CreateDirectory(Path.GetDirectoryName(fullPath)); }
            catch (Exception e) { ctx.Toasts?.Show(L10n.Format("msg.saveFailed", e.Message), ToastKind.Error); Done("failed: " + e.Message); return false; }
            var r = ctx.Ops.SaveScene(fullPath, new SaveOptions { Thumbnail = ThumbnailMode.Render, Collision = collision });
            if (!r.Ok)
            {
                ctx.Toasts?.Show(L10n.Format("msg.saveFailed", r.Message), ToastKind.Error);
                Done("failed: " + r.Message);
                return false;
            }
            fullPath = ((SaveResult)r.Value).SavedPath;
            CurrentPath = fullPath;
            Recent.Touch(fullPath);
            ctx.Toasts?.Show(L10n.Format("files.saved", Path.GetFileName(fullPath)), ToastKind.Success);
            Done("saved");
            return true;
        }

        // ------------------------------------------------------------------ recent / quit

        /// <summary>The File ▸ Recent submenu (missing files disabled).</summary>
        public List<MenuItem> RecentMenu()
        {
            var l = new List<MenuItem>();
            int i = 0;
            foreach (var f in Recent.Files)
            {
                string p = f;
                l.Add(new MenuItem { Id = "recent-" + i++, Text = Path.GetFileNameWithoutExtension(p), Disabled = !File.Exists(p), Run = () => Load(p) });
            }
            if (l.Count == 0) l.Add(new MenuItem { Id = "recent-none", Text = L10n.Get("files.noRecent"), Disabled = true });
            return l;
        }

        /// <summary>File ▸ Quit / app.quit: asks about unsaved changes, then quits.</summary>
        public void Quit() => IfSaved(() => { quitConfirmed = true; Done("quit"); Application.Quit(); }, "dialog.unsaved.quit");

        /// <summary>Application.wantsToQuit: true lets the quit through. A changed scene asks first (Save / Don't save /
        /// Cancel), except for the bridge's unattended app.quit (AppCommands.QuitRequested).</summary>
        public bool WantsToQuit()
        {
            if (quitConfirmed || HS2Next.App.Commands.AppCommands.QuitRequested || !IsDirty || ctx.Dialogs == null) return true;
            if (!prompting) Quit();
            return false;
        }
    }
}
