// view.isolate: "show only the selection" as a view-only filter that is not
// stored. The scene runtime owns it (SceneRuntime.SetIsolate) and folds it into the node visibility it writes
// (Renderer.forceRenderingOff on the own renderers of characters and items): the nodes
// outside the isolated set (the isolated nodes and what lies under them) are not drawn, nodes added, rebuilt or moved
// while it is on follow it, and ending it restores each node's own visibility; the document stays as it is. The map,
// the light helpers and the camera icons are left alone (an item's gimmick icon is one of its own renderers and goes
// with it). Captures render through their own cameras but use the same renderers, so an isolated view also isolates
// captures (the user sees what will be captured; toggled off by the same action).
using System.Collections.Generic;

namespace HS2Next.UI.Panels
{
    public static class Isolate
    {
        /// <summary>The own renderers isolate keeps from drawing now (0 when off).</summary>
        public static int HiddenCount(UiContext ctx) => ctx?.Runtime?.IsolateHiddenCount() ?? 0;

        public static void Apply(UiContext ctx, HashSet<string> keep) => ctx?.Runtime?.SetIsolate(keep);

        public static void Clear(UiContext ctx) => ctx?.Runtime?.SetIsolate(null);
    }
}
