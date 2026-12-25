// The `history` panel (right sidebar by default): the redo entries (dimmed, next one nearest), then the
// undo entries newest first; clicking an entry undoes / redoes repeatedly up to it (one HistoryChanged per step).
// Rebuilt on HistoryChanged while shown (a hidden panel refills when it is shown again) and once after a multi-step click.
// Rows are named "history-undo-<i>" / "history-redo-<i>".
using System.Collections.Generic;
using HS2Next.UI.Core;
using UnityEngine.UIElements;

namespace HS2Next.UI
{
    public static class HistoryPanel
    {
        public const string Id = "history";

        public static void Register(UiContext ctx) =>
            ctx.Registry.Panels.Register(Id, "panel.history", LayoutRegions.Right, Build, ActionScope.Global, 100);

        static VisualElement Build(UiContext ctx)
        {
            var list = new ScrollView { name = "history-list" };
            bool dirty = true, stepping = false;
            // the list is on a panel and neither it nor an ancestor is hidden (an inactive tab, a collapsed region)
            bool Shown()
            {
                if (list.panel == null) return false;
                for (VisualElement e = list; e != null; e = e.parent)
                    if (e.style.display == DisplayStyle.None || e.resolvedStyle.display == DisplayStyle.None) return false;
                return true;
            }
            void Request()
            {
                dirty = true;
                if (!stepping && Shown()) Fill();
            }
            // runs the action n times and refills once at the end
            void Steps(string action, int n)
            {
                stepping = true;
                try { for (int k = 0; k < n; k++) ctx.Registry.Run(action, "history"); }
                finally { stepping = false; }
                if (dirty) Request();
            }
            void Fill()
            {
                dirty = false;
                list.Clear();
                var bus = ctx.Session.Commands;
                var redo = bus.RedoList;
                for (int i = redo.Count - 1; i >= 0; i--)
                {
                    int steps = i + 1;
                    var b = new Button(() => Steps(ActionIds.Redo, steps)) { name = "history-redo-" + i, text = redo[i].Label };
                    b.AddToClassList("hs-history__row");
                    b.AddToClassList("hs-history__row--redo");
                    list.Add(b);
                }
                var undo = bus.UndoList;
                for (int i = 0; i < undo.Count; i++)
                {
                    int steps = i;
                    var b = new Button(() => Steps(ActionIds.Undo, steps)) { name = "history-undo-" + i, text = undo[i].Label };
                    b.AddToClassList("hs-history__row");
                    if (i == 0) b.AddToClassList("hs-history__row--current");
                    list.Add(b);
                }
                var origin = new Button(() => Steps(ActionIds.Undo, ctx.Session.Commands.UndoList.Count)) { name = "history-origin" };
                Loc.Bind(origin, "history.origin");
                origin.AddToClassList("hs-history__row");
                list.Add(origin);
            }
            ctx.HistoryChanged += _ => Request();
            ctx.SceneLoaded += _ => Request();
            // fires when the tab or its region becomes displayed and gets a layout: a refill missed while hidden runs here
            list.RegisterCallback<GeometryChangedEvent>(_ => { if (dirty && !stepping && Shown()) Fill(); });
            Fill();
            return list;
        }
    }
}
