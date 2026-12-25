// The «Messages» panel in the Studio UI (7.4a): the panel "messages" (default region bottom) and the action messages.panel (View menu,
// unbound; also the last entry of the status bar's findings menu), which opens the panel's region with the panel shown, or collapses it
// when it is the shown panel. The panel appears only when asked for (LazyPanel): an older layout.json loads unchanged, and nothing is
// built before the panel is first shown.
using HS2Next.UI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public sealed class MessagesUiModule : IUiModule
    {
        public const string PanelId = "messages";
        public const string TitleKey = "panel.messages";

        public int Order => 49;

        static readonly LazyPanel lazy = new LazyPanel(PanelId, TitleKey, c => new MessagesPanel(c));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => lazy.Reset();

        public void Register(UiContext ctx) => lazy.Register(ctx, ActionIds.MessagesPanel);

        /// <summary>The panel is the shown tab of an open region.</summary>
        public static bool PanelShown(UiContext ctx) => lazy.Shown(ctx);

        /// <summary>Shows the panel (registering it on its first use) and returns it (null without a shell).</summary>
        public static MessagesPanel ShowPanel(UiContext ctx) => lazy.Show(ctx)?.Q<MessagesPanel>();
    }
}
