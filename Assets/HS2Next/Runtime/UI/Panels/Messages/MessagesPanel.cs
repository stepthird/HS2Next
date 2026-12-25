// The «Messages» panel (7.4a): the toasts and the findings of the session (UiContext.Messages), newest first, one row each with the time,
// the kind (info, warning, error), the full text (a failed operation's localised headline, its code and the engine's message; a finding's
// code and message, uncut) and the node it concerns when there is one (a click on it selects the node). A click on a row selects it.
// Header: the severity filter (all / warnings and errors / errors), «Copy» (the selected row), «Copy all» (the rows shown, oldest first) to
// the system clipboard, «Clear» (empties the log; the session's findings stay), the count of rows shown. Rebuilt on a change of the log
// while shown (a hidden panel refills when it is shown again). Elements: messages-filter, messages-copy, messages-copyall,
// messages-clear, messages-status, messages-list, rows messages-row-<i> (0 = newest shown) with -time, -kind, -text and -node.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HS2Next.UI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public sealed class MessagesPanel : VisualElement
    {
        public const string FilterAll = "all", FilterWarning = "warning", FilterError = "error";
        public const string SelectedClass = "hs-messages__row--selected";
        static readonly List<string> Filters = new List<string> { FilterAll, FilterWarning, FilterError };

        readonly UiContext ctx;
        readonly DropdownField filter;
        readonly ScrollView list;
        readonly Label status;
        readonly List<MessageEntry> shown = new List<MessageEntry>();
        MessageEntry selected;
        bool dirty = true, attached;
        string note;

        /// <summary>The rows shown, newest first.</summary>
        public IReadOnlyList<MessageEntry> Shown => shown;
        public MessageEntry Selected => selected;
        /// <summary>The filter: all, warning (warnings and errors) or error.</summary>
        public string Filter => filter.value;
        /// <summary>The text the last «Copy» / «Copy all» put on the clipboard.</summary>
        public string LastCopied { get; private set; }

        /// <summary>Where «Copy» and «Copy all» put their text: the system clipboard (GUIUtility.systemCopyBuffer, as the browsers'
        /// «Copy file name» does). Tests replace it so that they neither read nor write the machine's clipboard.</summary>
        public static Action<string> ClipboardWriter = t => GUIUtility.systemCopyBuffer = t;

        public MessagesPanel(UiContext ctx)
        {
            this.ctx = ctx;
            name = "messages";
            PanelKit.Style(this);
            style.flexGrow = 1;
            var header = new VisualElement();
            header.AddToClassList("hs-panel__header");
            filter = new DropdownField { name = "messages-filter", choices = Filters, value = FilterAll };
            Loc.Bind(filter, "messages.filter", (e, t) => ((DropdownField)e).label = t);
            filter.formatListItemCallback = v => L10n.Get("messages.filter." + v);
            filter.formatSelectedValueCallback = filter.formatListItemCallback;
            filter.RegisterValueChangedCallback(_ => { note = null; Request(); });
            header.Add(filter);
            header.Add(Named(Loc.Button("messages.copy", CopySelected), "messages-copy"));
            header.Add(Named(Loc.Button("messages.copyAll", CopyAll), "messages-copyall"));
            header.Add(Named(Loc.Button("messages.clear", Clear), "messages-clear"));
            status = new Label { name = "messages-status" };
            status.AddToClassList("hs-status-text");
            header.Add(status);
            Add(header);
            list = new ScrollView(ScrollViewMode.Vertical) { name = "messages-list", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("hs-grow");
            Add(list);
            RegisterCallback<AttachToPanelEvent>(_ => Attach(true));
            RegisterCallback<DetachFromPanelEvent>(_ => Attach(false));
            // fires when the tab or its region becomes displayed and gets a layout: a refill missed while hidden runs here
            list.RegisterCallback<GeometryChangedEvent>(_ => { if (dirty && IsShown()) Fill(); });
            Fill();
        }

        static Button Named(Button b, string n) { b.name = n; return b; }

        void Attach(bool on)
        {
            if (on == attached) return;
            attached = on;
            if (on) { ctx.Messages.Changed += OnLog; ctx.ViewStateChanged += OnView; Request(); }
            else { ctx.Messages.Changed -= OnLog; ctx.ViewStateChanged -= OnView; }
        }

        void OnLog() { note = null; Request(); }

        void OnView(string what) { if (what == "language") Request(); }

        bool IsShown()
        {
            if (panel == null) return false;
            for (VisualElement e = this; e != null; e = e.parent)
                if (e.style.display == DisplayStyle.None || e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        void Request()
        {
            dirty = true;
            if (IsShown()) Fill();
        }

        static int Rank(MessageKind k) => k == MessageKind.Error ? 2 : k == MessageKind.Warning ? 1 : 0;

        bool Passes(MessageEntry e) =>
            filter.value == FilterError ? e.Kind == MessageKind.Error : filter.value == FilterWarning ? Rank(e.Kind) >= 1 : true;

        /// <summary>Rebuilds the rows from the log (tests call it to read the rows at once).</summary>
        public void Fill()
        {
            dirty = false;
            list.Clear();
            shown.Clear();
            var all = ctx.Messages.Entries;
            for (int i = all.Count - 1; i >= 0; i--) if (Passes(all[i])) shown.Add(all[i]);
            if (selected != null && !shown.Contains(selected)) selected = null;
            for (int i = 0; i < shown.Count; i++) list.Add(Row(shown[i], i));
            if (shown.Count == 0)
            {
                var empty = Loc.Label("messages.empty");
                empty.name = "messages-empty";
                empty.AddToClassList("hs-panel__empty");
                list.Add(empty);
            }
            status.text = note ?? L10n.Format("messages.count", shown.Count, all.Count);
        }

        VisualElement Row(MessageEntry e, int i)
        {
            string n = "messages-row-" + i;
            var row = new VisualElement { name = n, userData = e };
            row.AddToClassList("hs-messages__row");
            row.AddToClassList("hs-messages__row--" + e.Kind.ToString().ToLowerInvariant());
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexStart;
            row.style.paddingLeft = 4; row.style.paddingRight = 4; row.style.paddingTop = 1; row.style.paddingBottom = 1;
            if (e == selected) Mark(row, true);
            var time = new Label(e.Time.ToString("HH:mm:ss")) { name = n + "-time" };
            time.AddToClassList("hs-text--dim");
            time.style.width = 64; time.style.flexShrink = 0;
            var kind = new Label(KindText(e.Kind)) { name = n + "-kind" };
            kind.style.width = 72; kind.style.flexShrink = 0;
            if (e.Kind == MessageKind.Error) kind.AddToClassList("hs-text--error");
            else if (e.Kind == MessageKind.Warning) kind.AddToClassList("hs-text--warning");
            var text = new Label(e.Text) { name = n + "-text" };
            text.style.flexGrow = 1; text.style.flexShrink = 1; text.style.whiteSpace = WhiteSpace.Normal;
            row.Add(time); row.Add(kind); row.Add(text);
            if (e.NodeId != null)
            {
                var node = ctx.Model.Find(e.NodeId);
                string id = e.NodeId;
                var link = new Button(() => { if (ctx.Model.Find(id) != null) ctx.Ops.Select(new[] { id }); }) { name = n + "-node", text = node != null ? node.Label : id };
                link.tooltip = L10n.Format("messages.nodeTip", node != null ? node.Label : id);
                link.SetEnabled(node != null);
                link.style.flexShrink = 0;
                row.Add(link);
            }
            row.RegisterCallback<PointerDownEvent>(ev =>
            {
                if (ev.button != 0) return;
                selected = e;
                foreach (var r in list.Children()) Mark(r, r.userData == e);
            });
            return row;
        }

        static void Mark(VisualElement row, bool on)
        {
            row.EnableInClassList(SelectedClass, on);
            row.style.backgroundColor = on ? new Color(1f, 1f, 1f, 0.08f) : new StyleColor(StyleKeyword.Null);
        }

        static string KindText(MessageKind k) => L10n.Get("messages.kind." + k.ToString().ToLowerInvariant());

        /// <summary>One entry as a line of text: "HH:mm:ss  Kind  text", then "  [node label (id)]" when it concerns a node.</summary>
        public string LineOf(MessageEntry e)
        {
            var node = e.NodeId != null ? ctx.Model.Find(e.NodeId) : null;
            return e.Time.ToString("HH:mm:ss") + "  " + KindText(e.Kind) + "  " + e.Text + (e.NodeId != null ? "  [" + (node != null ? node.Label + " (" + e.NodeId + ")" : e.NodeId) + "]" : "");
        }

        /// <summary>Selects a shown row by its index (0 = newest); false when there is none.</summary>
        public bool Select(int i)
        {
            if (i < 0 || i >= shown.Count) return false;
            selected = shown[i];
            foreach (var r in list.Children()) Mark(r, r.userData == selected);
            return true;
        }

        void CopySelected()
        {
            if (selected == null) { Note(L10n.Get("messages.noneSelected")); return; }
            Copy(LineOf(selected), 1);
        }

        void CopyAll()
        {
            var lines = new StringBuilder();
            for (int i = shown.Count - 1; i >= 0; i--) lines.Append(LineOf(shown[i])).Append('\n');
            Copy(lines.ToString(), shown.Count);
        }

        void Copy(string text, int count)
        {
            LastCopied = text;
            try { ClipboardWriter?.Invoke(text); }
            catch (Exception e) { Debug.LogWarning("[ui] messages: copy failed: " + e.Message); }
            Note(L10n.Format("messages.copied", count));
        }

        void Note(string text)
        {
            note = text;
            status.text = text;
        }

        void Clear()
        {
            note = null;
            selected = null;
            ctx.Messages.Clear();
            Fill();
        }
    }
}
