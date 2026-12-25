// Toasts: bottom-right, 4 s, a stack of at most 3 (the oldest leaves first), for
// results HS2 showed as notifications (save done, load failed) and for refused operations (HS2Next says why). Kinds
// Info / Success / Warning / Error (class hs-toast--<kind>). Every toast is also logged. A toast holds no control and
// takes no pointer event: a press where it is shown reaches what lies under it (a slider of a panel, the view), so a
// toast never eats the user's press (7.4: the save toast over the «Hair physics» panel's first slider); it leaves by
// its time or when newer ones push it out. Every toast is also raised as Shown (7.4a): the «Messages» panel keeps them,
// with the failure's code and the node it concerns when the caller gives them.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Widgets
{
    public enum ToastKind { Info, Success, Warning, Error }

    /// <summary>One toast as it was shown (the «Messages» panel's source): local time, kind, text, the failure's code and the node, when known.</summary>
    public sealed class ToastRecord
    {
        public DateTime Time;
        public ToastKind Kind;
        public string Text;
        /// <summary>The code of a failed operation (CommandCodes / BridgeCodes) or null.</summary>
        public string Code;
        /// <summary>The node the toast concerns, or null.</summary>
        public string NodeId;
    }

    public sealed class Toasts
    {
        public const int MaxVisible = 3;
        public const float DefaultSeconds = 4f;
        /// <summary>The texts kept in <see cref="History"/> (7.4a: 200, was 50).</summary>
        public const int HistoryLimit = 200;
        readonly VisualElement stack;
        readonly List<(VisualElement el, float until)> live = new List<(VisualElement, float)>();
        /// <summary>The texts shown so far as "&lt;Kind&gt;: &lt;text&gt;" (newest last; at most <see cref="HistoryLimit"/>), for tests and `ui.state`.</summary>
        public readonly List<string> History = new List<string>();
        /// <summary>Raised for every toast shown (after it is in <see cref="History"/>).</summary>
        public event Action<ToastRecord> Shown;

        public Toasts(VisualElement stackElement)
        {
            stack = stackElement;
            stack.AddToClassList("hs-toast-stack");
            stack.pickingMode = PickingMode.Ignore;
        }

        public VisualElement Show(string text, ToastKind kind = ToastKind.Info, float seconds = DefaultSeconds) => Show(text, kind, seconds, null, null);

        /// <summary>Shows a toast that carries a failure's <paramref name="code"/> and the <paramref name="nodeId"/> it concerns (either may be null).</summary>
        public VisualElement Show(string text, ToastKind kind, float seconds, string code, string nodeId)
        {
            if (string.IsNullOrEmpty(text)) return null;
            History.Add(kind + ": " + text);
            if (History.Count > HistoryLimit) History.RemoveAt(0);
            UiContext.Guard(Shown, new ToastRecord { Time = DateTime.Now, Kind = kind, Text = text, Code = code, NodeId = nodeId });
            if (kind == ToastKind.Error) Debug.LogWarning("[ui] toast: " + text); else Debug.Log("[ui] toast: " + text);
            var el = new Label(text) { name = "toast" };
            el.AddToClassList("hs-toast");
            el.AddToClassList("hs-toast--" + kind.ToString().ToLowerInvariant());
            el.pickingMode = PickingMode.Ignore;   // passes every pointer event to what lies under it (a Label has no child that picks)
            stack.Add(el);
            live.Add((el, Time.realtimeSinceStartup + Mathf.Max(0.5f, seconds)));
            while (live.Count > MaxVisible) Remove(live[0].el);
            return el;
        }

        void Remove(VisualElement el)
        {
            for (int i = 0; i < live.Count; i++) if (live[i].el == el) { live.RemoveAt(i); break; }
            el.RemoveFromHierarchy();
        }

        /// <summary>Expires old toasts (UiHost.Update).</summary>
        public void Tick()
        {
            float now = Time.realtimeSinceStartup;
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i].until <= now) Remove(live[i].el);
        }

        public int Count => live.Count;
    }

    /// <summary>Tooltips: an element's `tooltip` shown after 500 ms of hover near the pointer (runtime panels have no
    /// built-in tooltip display). One shared label in the overlay layer.</summary>
    public sealed class Tooltips
    {
        public const float DelaySeconds = 0.5f;
        VisualElement root;
        readonly Label label;
        VisualElement hovered;
        float since = -1;
        Vector2 pos;

        public Tooltips(VisualElement root, VisualElement overlay)
        {
            this.root = root;
            label = new Label { name = "tooltip", pickingMode = PickingMode.Ignore };
            label.AddToClassList("hs-tooltip");
            label.style.display = DisplayStyle.None;
            overlay.Add(label);
            Listen(root, true);
        }

        void Listen(VisualElement on, bool add)
        {
            if (add)
            {
                on.RegisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
                on.RegisterCallback<PointerLeaveEvent>(OnLeave);
                on.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            }
            else
            {
                on.UnregisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
                on.UnregisterCallback<PointerLeaveEvent>(OnLeave);
                on.UnregisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            }
        }

        /// <summary>Follows the shell to a new panel root: the pointer callbacks move from the old root to the new one (the
        /// label stays in the overlay, which moves with the shell's content).</summary>
        public void MoveTo(VisualElement newRoot)
        {
            if (newRoot == null || newRoot == root) return;
            Listen(root, false);
            Hide();
            root = newRoot;
            Listen(root, true);
        }

        void OnLeave(PointerLeaveEvent e) => Hide();
        void OnDown(PointerDownEvent e) => Hide();

        void OnMove(PointerMoveEvent e)
        {
            // a move with a button held (a drag) is not hover: the tooltip stays hidden until the buttons are released
            if (e.pressedButtons != 0) { if (hovered != null || since >= 0) Hide(); return; }
            pos = e.position;
            VisualElement t = null;
            for (var v = e.target as VisualElement; v != null; v = v.hierarchy.parent)
                if (!string.IsNullOrEmpty(v.tooltip)) { t = v; break; }
            if (t != hovered) { hovered = t; since = t != null ? Time.realtimeSinceStartup : -1; label.style.display = DisplayStyle.None; }
        }

        void Hide() { hovered = null; since = -1; label.style.display = DisplayStyle.None; }

        public void Tick()
        {
            if (hovered == null || since < 0) return;
            if (hovered.panel == null) { Hide(); return; }
            if (label.style.display == DisplayStyle.None && Time.realtimeSinceStartup - since >= DelaySeconds)
            {
                label.text = hovered.tooltip;
                label.style.left = Mathf.Min(pos.x + 12, root.layout.width - 320);
                label.style.top = Mathf.Min(pos.y + 18, root.layout.height - 40);
                label.style.display = DisplayStyle.Flex;
                label.BringToFront();
            }
        }
    }
}
