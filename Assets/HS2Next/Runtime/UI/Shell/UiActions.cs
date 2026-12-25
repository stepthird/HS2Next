// The shell's actions: behaviours for the manifest ids the shell owns - undo / redo,
// transform copy / paste, move to pivot, tools, space, pivot, snap, view toggles, camera, language and
// layout, and view.physics (7.4a: the physics of the selected characters, as chara.motion {physics}). Edit, file, add and
// help actions are registered by the Workspace, Files, Add and Setup modules. Arguments: tool.space {space}, view toggles
// {on}, view.lightHelpers {mode}, ui.language {language}.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.App.Commands;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Core;
using HS2Next.UI.Viewport;
using UnityEngine;

namespace HS2Next.UI
{
    public static class UiActions
    {
        /// <summary>The app-memory transform clipboard (edit.copyTransform / pasteTransform; not the OS clipboard).</summary>
        public static (Vector3 pos, Vector3 rot, Vector3 scale)? TransformClipboard;

        public static void Register(UiContext ctx)
        {
            var a = ctx.Registry.Actions;
            var bus = ctx.Session.Commands;
            CameraController Cam() => ctx.Viewport?.Camera;
            List<string> Sel() => new List<string>(ctx.Selection.Ids);
            bool HasSel() => ctx.Selection.Count > 0;
            object Show(OpResult r) { ctx.ShowResult(r); return r?.Ok ?? false; }

            // ---------------- edit
            // the warnings of failed plugin history callbacks are taken here and shown as toasts, so none is left for a
            // later bridge undo / redo reply
            object UndoRedo(bool undo)
            {
                var r = OpResult.From(undo ? bus.Undo() : bus.Redo());
                r.Warnings.AddRange(bus.TakeWarnings());
                return Show(r);
            }
            a.Register(ActionIds.Undo, _ => UndoRedo(true), () => bus.CanUndo);
            a.Register(ActionIds.Redo, _ => UndoRedo(false), () => bus.CanRedo);
            a.Register(ActionIds.CopyTransform, _ =>
            {
                var n = ctx.Model.Find(ctx.Selection.Primary);
                if (n == null) return null;
                var t = n.Doc.Transform;
                TransformClipboard = (new Vector3(t.Pos.X, t.Pos.Y, t.Pos.Z), new Vector3(t.Rot.X, t.Rot.Y, t.Rot.Z), new Vector3(t.Scale.X, t.Scale.Y, t.Scale.Z));
                ctx.Toasts.Show(ctx.L10n.Get("msg.transformCopied"));
                return true;
            }, HasSel);
            a.Register(ActionIds.PasteTransform, _ =>
            {
                var c = TransformClipboard.Value;
                return Show(ctx.Ops.SetTransform(Sel(), c.pos, c.rot, c.scale, UiContext.User()));
            }, () => HasSel() && TransformClipboard != null);
            a.Register(ActionIds.MoveToPivot, _ => Show(ctx.Ops.MoveToPivot(Sel(), UiContext.User())), HasSel);

            // ---------------- tools
            void Tool(string id, GizmoTool t) { var d = a.Register(id, _ => { ctx.Tool = t; return t.ToString(); }); d.IsChecked = () => ctx.Tool == t; }
            Tool(ActionIds.ToolSelect, GizmoTool.Select);
            Tool(ActionIds.ToolMove, GizmoTool.Move);
            Tool(ActionIds.ToolRotate, GizmoTool.Rotate);
            Tool(ActionIds.ToolScale, GizmoTool.Scale);
            a.Register(ActionIds.ToolSpace, call =>
            {
                var s = call.Arg("space") as string;
                ctx.Space = s != null && Enum.TryParse(s, true, out GizmoSpace sp) && Enum.IsDefined(typeof(GizmoSpace), sp) ? sp : (GizmoSpace)(((int)ctx.Space + 1) % 4);
                return ctx.Space.ToString();
            });
            a.Register(ActionIds.ToolPivot, _ => { ctx.Pivot = ctx.Pivot == GizmoPivot.Individual ? GizmoPivot.SelectionCentre : GizmoPivot.Individual; return ctx.Pivot.ToString(); });
            var snap = a.Register(ActionIds.ToolSnapToggle, _ => { ctx.Snap = !ctx.Snap; return ctx.Snap; });
            snap.IsChecked = () => ctx.Snap;

            // ---------------- view toggles (options; view state)
            void Toggle(string id, string option)
            {
                var d = a.Register(id, call => call.Arg("on") is bool on ? SetOpt(ctx, option, on) : ctx.Options.Toggle(option));
                d.IsChecked = () => ctx.Options.Bool(option);
            }
            Toggle(ActionIds.ViewGizmos, OptionDefs.ViewGizmos);
            Toggle(ActionIds.ViewPlanes, OptionDefs.ViewPlanes);
            Toggle(ActionIds.ViewCentre, OptionDefs.ViewCentre);
            Toggle(ActionIds.ViewPivotMarker, OptionDefs.ViewPivotMarker);
            Toggle(ActionIds.ViewGimmickIcons, OptionDefs.ViewGimmickIcons);
            Toggle(ActionIds.ViewCameraIcons, OptionDefs.ViewCameraIcons);
            Toggle(ActionIds.ViewKinematicHandles, OptionDefs.ViewKinematicHandles);
            Toggle(ActionIds.ViewFps, OptionDefs.ViewFps);
            var lh = a.Register(ActionIds.ViewLightHelpers, call =>
            {
                string cur = ctx.Options.String(OptionDefs.ViewLightHelpers);
                string next = call.Arg("mode") as string ?? (cur == "selected" ? "all" : cur == "all" ? "none" : "selected");
                ctx.Options.Set(OptionDefs.ViewLightHelpers, next);
                return next;
            });
            lh.IsChecked = () => ctx.Options.String(OptionDefs.ViewLightHelpers) != "none";
            a.Register(ActionIds.ViewPanels, _ => { ctx.Shell?.TogglePanels(); return true; });

            // ---------------- camera
            a.Register(ActionIds.CameraReset, _ => { Cam()?.Reset(); return true; });
            a.Register(ActionIds.CameraResetAngles, _ => { Cam()?.ResetAngles(); return true; });
            a.Register(ActionIds.CameraRollReset, _ => { Cam()?.ResetRoll(); return true; });
            a.Register(ActionIds.CameraFovReset, _ => { Cam()?.ResetFov(); return true; });
            a.Register(ActionIds.CameraFrame, _ =>
            {
                bool hs2 = ctx.Keys.PresetName == Keymap.Hs2StudioPreset;
                var ids = hs2 ? (ctx.Selection.Primary != null ? new List<string> { ctx.Selection.Primary } : new List<string>()) : Sel();
                return Cam()?.Frame(ids, fit: !hs2) ?? false;
            }, HasSel);
            void Held(string id, Action<CameraController, float, double> f) =>
                a.Register(id, call => { var c = Cam(); if (c != null) f(c, (float)call.DeltaTime, call.Speed); return null; });
            Held(ActionIds.CameraMoveLeft, (c, dt, s) => c.Move(Vector3.left, dt, s));
            Held(ActionIds.CameraMoveRight, (c, dt, s) => c.Move(Vector3.right, dt, s));
            Held(ActionIds.CameraMoveForward, (c, dt, s) => c.Move(Vector3.forward, dt, s));
            Held(ActionIds.CameraMoveBack, (c, dt, s) => c.Move(Vector3.back, dt, s));
            Held(ActionIds.CameraMoveUp, (c, dt, s) => c.Move(Vector3.up, dt, s));
            Held(ActionIds.CameraMoveDown, (c, dt, s) => c.Move(Vector3.down, dt, s));
            Held(ActionIds.CameraDollyIn, (c, dt, s) => c.Dolly(-1, dt, s));
            Held(ActionIds.CameraDollyOut, (c, dt, s) => c.Dolly(1, dt, s));
            Held(ActionIds.CameraOrbitLeft, (c, dt, s) => c.OrbitKey(-1, 0, dt, s));
            Held(ActionIds.CameraOrbitRight, (c, dt, s) => c.OrbitKey(1, 0, dt, s));
            Held(ActionIds.CameraOrbitUp, (c, dt, s) => c.OrbitKey(0, -1, dt, s));
            Held(ActionIds.CameraOrbitDown, (c, dt, s) => c.OrbitKey(0, 1, dt, s));
            Held(ActionIds.CameraRollPlus, (c, dt, s) => c.Roll(1, dt, s));
            Held(ActionIds.CameraRollMinus, (c, dt, s) => c.Roll(-1, dt, s));
            Held(ActionIds.CameraFovUp, (c, dt, s) => c.Fov(1, dt, s));
            Held(ActionIds.CameraFovDown, (c, dt, s) => c.Fov(-1, dt, s));
            for (int i = 0; i < 10; i++)
            {
                int slot = i;
                a.Register(ActionIds.CameraSlotLoad(i), _ => Show(ctx.Ops.LoadCameraSlot(slot, UiContext.User())));
                a.Register(ActionIds.CameraSlotSave(i), _ => Show(ctx.Ops.SaveCameraSlot(slot, UiContext.User())));
            }
            a.Register(ActionIds.CameraNextObject, _ =>
            {
                var cams = ctx.Model.PreOrder().Where(n => n.Kind == NodeKind.Camera).Select(n => n.Id).ToList();
                if (cams.Count == 0) return null;
                string cur = ctx.Runtime?.GetPart<SceneViewCamera>()?.ActiveCameraId;
                int k = cur == null ? 0 : (cams.IndexOf(cur) + 1) % (cams.Count + 1);
                return Show(ctx.Ops.SetActiveCamera(k < cams.Count ? cams[k] : null, UiContext.User()));
            });
            a.Register(ActionIds.CameraRelease, _ => Show(ctx.Ops.SetActiveCamera(null, UiContext.User())),
                () => ctx.Runtime?.GetPart<SceneViewCamera>()?.ActiveCameraId != null);

            // ---------------- ui
            a.Register(ActionIds.UiLanguage, call =>
            {
                string lang = call.Arg("language") as string;
                if (lang == null)
                {
                    var order = new[] { L10nTable.En, L10nTable.Ja, L10nTable.ZhHans };
                    lang = order[(Array.IndexOf(order, ctx.L10n.Language) + 1) % order.Length];
                }
                ctx.Host?.SetLanguage(lang, save: true);
                return ctx.L10n.Language;
            });
            a.Register(ActionIds.UiResetLayout, _ => { ctx.Shell?.ResetLayout(); return true; });

            // ---------------- physics of the selected characters: HS2's shape.physics through the path of chara.motion {physics}
            var ph = a.Register(ActionIds.ViewPhysics, _ => TogglePhysics(ctx), () => PhysicsTargets(ctx).Count > 0);
            ph.IsChecked = () => PhysicsTargets(ctx).Any(r => MotionOverrides.PhysicsOn(r.Motion));
        }

        static bool SetOpt(UiContext ctx, string key, bool on) { ctx.Options.Set(key, on); return on; }

        /// <summary>The built characters of the selection (primary first) whose physics view.physics switches.</summary>
        public static List<CharaRealization> PhysicsTargets(UiContext ctx)
        {
            var l = new List<CharaRealization>();
            var rt = ctx.Runtime;
            if (rt == null) return l;
            foreach (var id in ctx.Selection.Ids)
            {
                var n = ctx.Model.Find(id);
                if (n == null || n.Kind != NodeKind.Chara) continue;
                var r = rt.FindChara(id);
                if (r != null && r.State == RealizationState.Built && !r.InGraveyard && r.Root && r.Motion) l.Add(r);
            }
            return l;
        }

        /// <summary>
        /// view.physics: when any selected character has its physics on, all of them off, else all on (MotionOverrides.SetPhysicsRecorded, as
        /// chara.motion {physics}: runtime only, not saved, no history entry; a scene load turns it on again). A toast says what was done.
        /// Returns the new state, or null without a built character.
        /// </summary>
        static object TogglePhysics(UiContext ctx)
        {
            var targets = PhysicsTargets(ctx);
            if (targets.Count == 0) return null;
            bool on = !targets.Any(r => MotionOverrides.PhysicsOn(r.Motion));
            var ov = MotionOverrides.For(ctx.Runtime);
            foreach (var r in targets) ov.SetPhysicsRecorded(r.NodeId, r.Motion, on);
            ctx.Toasts?.Show(ctx.L10n.Format(on ? "msg.physicsOn" : "msg.physicsOff", targets.Count));
            ctx.RaiseView("physics");
            return on;
        }
    }
}
