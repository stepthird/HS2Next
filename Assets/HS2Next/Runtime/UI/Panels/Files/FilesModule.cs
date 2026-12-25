// Package C's files module: the actions file.new, file.open,
// file.save, file.saveAs (args {name, title, overwrite} save without the prompt: ui.action automation and UI1),
// file.import (args {path}), file.options, app.quit, help.keys; the scene file state (SceneFiles: current file, recent
// files, the unsaved-changes prompt, the quit hook).
using System;
using System.IO;
using HS2Next.UI.Core;
using HS2Next.UI.Widgets;

namespace HS2Next.UI.Panels
{
    public sealed class FilesModule : IUiModule
    {
        public int Order => 120;

        public void Register(UiContext ctx)
        {
            var files = ctx.Files = new SceneFiles(ctx);
            var a = ctx.Registry.Actions;
            a.Register(ActionIds.FileNew, call =>
            {
                if (call.Arg("force") is bool f && f) return files.NewNow();
                files.New();
                return null;
            });
            a.Register(ActionIds.FileOpen, call =>
            {
                if (call.Arg("path") is string p && p.Length > 0) { string full = Resolve(files, p); files.Load(full); return full; }
                files.Open(false);
                return null;
            });
            a.Register(ActionIds.FileSave, _ => { files.Save(); return files.CurrentPath; });
            a.Register(ActionIds.FileSaveAs, call =>
            {
                if (call.Arg("name") is string n && n.Length > 0)
                {
                    string full = SceneLibrary.ResolveSaveName(files.SceneDir, n, out var why, out int extra);
                    if (full == null) return "bad name: " + why + (extra > 0 ? " (shorten by " + extra + ")" : "");
                    bool overwrite = call.Arg("overwrite") is bool o && o;
                    if (File.Exists(full) && !overwrite) return "exists";
                    return files.SaveTo(full, call.Arg("title") as string, overwrite ? HS2Next.Save.SaveCollision.Replace : HS2Next.Save.SaveCollision.Refuse) ? full : files.LastOutcome;
                }
                files.SaveAs();
                return null;
            });
            a.Register(ActionIds.FileImport, call =>
            {
                if (call.Arg("path") is string p && p.Length > 0) return files.Import(Resolve(files, p))?.NewIds;
                files.Open(true);
                return null;
            });
            a.Register(ActionIds.FileOptions, call =>
            {
                var op = OptionsPanel.Show(ctx);
                if (op != null && call.Arg("option") is string key) op.Reveal(key);   // args {option}: scrolled to that row (Phase 3.6 G)
                return null;
            });
            a.Register(ActionIds.AppQuit, _ => { files.Quit(); return null; });
            a.Register(ActionIds.HelpKeys, _ => { KeyOverlay.Show(ctx); return null; });
            FilePicker.DefaultBrowser = (kind, current, done) => ImageBrowser.Show(ctx, kind, current, done);
            HookRecentMenu(files);
        }

        /// <summary>
        /// File ▸ Recent: sets the toolbar's static hook `UiToolbar.RecentItems` (Func&lt;List&lt;MenuItem&gt;&gt;).
        /// </summary>
        static void HookRecentMenu(SceneFiles files)
        {
            UiToolbar.RecentItems = files.RecentMenu;
        }

        /// <summary>A path argument: absolute, or relative to &lt;UserData&gt;/scene (extension appended when missing).</summary>
        static string Resolve(SceneFiles files, string p)
        {
            if (!p.EndsWith(HS2Next.Save.SaveFormats.SceneExtension, StringComparison.OrdinalIgnoreCase)) p += HS2Next.Save.SaveFormats.SceneExtension;
            return Path.IsPathRooted(p) ? p : Path.Combine(files.SceneDir ?? "", p);
        }
    }
}
