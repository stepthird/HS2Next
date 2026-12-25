// Write routing of the widget factory (every document change from the UI goes
// through StudioOps): a FieldWrite (targets, expanded path, model-typed value, options) is routed to the StudioOps method
// owning that path by the longest registered prefix. The factory has no routes of its own: the inspector
// (InspectorSetup.Install) registers its writer for every prefix the schema rows use, and Option rows write the app
// options (view state). A row can also pass its own writer in FieldContext. Buttons ("ops.<Method>[:arg]", "ui.<thing>",
// or an action id) go through ButtonActions, whose handlers are registered the same way.
using System;
using System.Collections.Generic;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Core;

namespace HS2Next.UI.Binding
{
    public sealed class FieldWrite
    {
        public FieldSpec Spec;
        /// <summary>The expanded path (templates filled).</summary>
        public string Path;
        /// <summary>Target node ids (a single null = the scene).</summary>
        public IReadOnlyList<string> Targets;
        /// <summary>The value in the model's type (FieldValues.ToModel).</summary>
        public object Value;
        public ExecuteOptions Options;
        public bool IsScene => Targets.Count == 1 && Targets[0] == null;
    }

    public delegate OpResult FieldWriter(UiContext ctx, FieldWrite w);

    public static class FieldWriters
    {
        static readonly List<(string prefix, bool scene, FieldWriter w)> routes = new List<(string, bool, FieldWriter)>();

        /// <summary>Registers a writer for node paths (or scene paths) starting with <paramref name="prefix"/>; later and longer prefixes win.</summary>
        public static void Register(string prefix, FieldWriter writer, bool scene = false)
        {
            routes.RemoveAll(r => r.prefix == prefix && r.scene == scene);
            routes.Add((prefix, scene, writer));
        }

        public static FieldWriter Find(string path, bool scene)
        {
            FieldWriter best = null;
            int len = -1;
            for (int i = routes.Count - 1; i >= 0; i--)
            {
                var r = routes[i];
                if (r.scene != scene || !FieldPath.IsPrefixOf(r.prefix, path) || r.prefix.Length <= len) continue;
                best = r.w; len = r.prefix.Length;
            }
            return best;
        }

        /// <summary>Routes a write (Option rows: options; else the registered writer; none → unsupported, shown as a toast).</summary>
        public static OpResult Write(UiContext ctx, FieldWrite w)
        {
            if (w.Spec != null && w.Spec.Target == FieldTarget.Option)
            {
                ctx.Options.Set(w.Path, w.Value);
                return OpResult.Success();
            }
            var f = Find(w.Path, w.IsScene);
            if (f == null) return OpResult.Unsupported("no operation writes " + (w.IsScene ? "scene." : "") + w.Path);
            return f(ctx, w);
        }
    }

    /// <summary>A button row's action: (ctx, targets, argument after ':').</summary>
    public delegate OpResult ButtonAction(UiContext ctx, IReadOnlyList<string> targets, string arg);

    /// <summary>Handlers of FieldSpec.Action ("ops.ResetTransform:pos", "ui.chara.change", or an ActionIds id).</summary>
    public static class ButtonActions
    {
        static readonly Dictionary<string, ButtonAction> handlers = new Dictionary<string, ButtonAction>(StringComparer.Ordinal);

        public static void Register(string name, ButtonAction a) => handlers[name] = a;

        public static OpResult Run(UiContext ctx, string action, IReadOnlyList<string> targets)
        {
            if (string.IsNullOrEmpty(action)) return OpResult.NothingToDo();
            string name = action, arg = null;
            int colon = action.IndexOf(':');
            if (colon > 0) { name = action.Substring(0, colon); arg = action.Substring(colon + 1); }
            if (handlers.TryGetValue(name, out var h)) return h(ctx, targets, arg);
            if (ActionManifest.Contains(action))
            {
                var st = ctx.Registry.RunWith(action, new ActionInvocation { Source = "inspector", Args = ActionInvocation.NoArgs }, out var res);
                if (st == ActionRunStatus.Ran) return OpResult.Success();
                if (st == ActionRunStatus.Failed) return OpResult.Fail(CommandCodes.Internal, "action " + action + " threw: " + res);
                return OpResult.Unsupported("action " + action + ": " + st);
            }
            return OpResult.Unsupported("no handler for button " + action);
        }
    }
}
