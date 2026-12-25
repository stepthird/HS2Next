// The messages of the UI session (7.4a, the «Messages» panel's source): every toast (Toasts.Shown, subscribed by the shell when
// it builds its toasts) and every finding of the session (SceneFindings.Added: a new one, or a repeat merged into it, which
// moves its entry to the end with the new count), with the local time it arrived, its kind (info, warning, error), its full
// text, the failure's code and the node it concerns when known. The findings present when the log starts (the options' and
// key map's own) come first. At most Capacity entries (the oldest go first); Clear empties the log, not the session's
// findings. One per UiContext; main thread only.
using System;
using System.Collections.Generic;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.UI.Widgets;

namespace HS2Next.UI
{
    public enum MessageKind { Info, Warning, Error }

    public sealed class MessageEntry
    {
        public DateTime Time;
        public MessageKind Kind;
        /// <summary>The full text (a toast's text; a finding's "code: message", with "×n" for repeats).</summary>
        public string Text;
        public string Code;
        public string NodeId;
        /// <summary>The finding behind the entry, or null for a toast.</summary>
        public SceneFinding Finding;

        public static MessageKind Of(ToastKind k) => k == ToastKind.Error ? MessageKind.Error : k == ToastKind.Warning ? MessageKind.Warning : MessageKind.Info;
        public static MessageKind Of(FindingSeverity s) => s == FindingSeverity.Error ? MessageKind.Error : s == FindingSeverity.Warning ? MessageKind.Warning : MessageKind.Info;
    }

    public sealed class MessageLog
    {
        /// <summary>Entries kept (a toast's entry is an object of 7 fields and its text: about 100 B plus 2 B per character).</summary>
        public const int Capacity = 200;

        readonly List<MessageEntry> entries = new List<MessageEntry>();
        readonly SceneFindings findings;
        Toasts toasts;

        /// <summary>The entries, oldest first.</summary>
        public IReadOnlyList<MessageEntry> Entries => entries;
        public int Count => entries.Count;
        /// <summary>An entry was added or changed, or the log was cleared.</summary>
        public event Action Changed;

        internal MessageLog(SceneFindings sessionFindings)
        {
            findings = sessionFindings;
            if (findings == null) return;
            foreach (var f in findings) Add(FromFinding(f));
            findings.Added += OnFinding;
        }

        /// <summary>Follows a shell's toasts (a later shell's toasts replace the earlier ones).</summary>
        internal void Follow(Toasts t)
        {
            if (ReferenceEquals(t, toasts)) return;
            if (toasts != null) toasts.Shown -= OnToast;
            toasts = t;
            if (toasts != null) toasts.Shown += OnToast;
        }

        internal void Detach()
        {
            if (findings != null) findings.Added -= OnFinding;
            Follow(null);
        }

        void OnToast(ToastRecord t)
        {
            Add(new MessageEntry { Time = t.Time, Kind = MessageEntry.Of(t.Kind), Text = t.Text, Code = t.Code, NodeId = t.NodeId });
            UiContext.Guard(Changed);
        }

        static string FindingText(SceneFinding f) => (f.Code ?? "") + ": " + (f.Message ?? "") + (f.Count > 1 ? " ×" + f.Count : "");

        static MessageEntry FromFinding(SceneFinding f) =>
            new MessageEntry { Time = DateTime.Now, Kind = MessageEntry.Of(f.Severity), Text = FindingText(f), Code = f.Code, NodeId = f.NodeId, Finding = f };

        void OnFinding(SceneFinding f)
        {
            if (f == null) return;
            int i = entries.FindIndex(e => ReferenceEquals(e.Finding, f));
            if (i >= 0) entries.RemoveAt(i);   // a repeat: the entry moves to the end with its new count and time
            Add(FromFinding(f));
            UiContext.Guard(Changed);
        }

        void Add(MessageEntry e)
        {
            entries.Add(e);
            while (entries.Count > Capacity) entries.RemoveAt(0);
        }

        /// <summary>Empties the log (the session's findings stay; a later repeat of one comes back as a new entry).</summary>
        public void Clear()
        {
            entries.Clear();
            UiContext.Guard(Changed);
        }
    }
}
