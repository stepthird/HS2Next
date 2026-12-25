// Hair physics in the Studio UI: the panel "chains" «Hair physics» (default region bottom) and the action chains.panel (View menu,
// unbound), which opens the panel's region with the panel shown, or collapses it when it is the shown panel. As the Drape panel, the panel appears only when asked
// for (LazyPanel): it is registered at start only when layout.json already lists it, otherwise by its first action, so that the bottom region stays collapsed until the
// user opens it. The section «Hair physics» of the character's State tab (ChainsSection) opens it too. The panel and the section use the Drape panel's style sheet.
using HS2Next.UI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public sealed class ChainsUiModule : IUiModule
    {
        public const string PanelId = "chains";
        public const string TitleKey = "panel.chains";

        public int Order => 53;

        static readonly LazyPanel lazy = new LazyPanel(PanelId, TitleKey, c => new ChainsPanel(c));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => lazy.Reset();

        public void Register(UiContext ctx) => lazy.Register(ctx, ActionIds.ChainsPanel);

        /// <summary>The panel is the shown tab of an open region.</summary>
        public static bool PanelShown(UiContext ctx) => lazy.Shown(ctx);

        /// <summary>Shows the panel and returns it (null without a shell).</summary>
        public static ChainsPanel Show(UiContext ctx)
        {
            var root = lazy.Show(ctx);
            return root as ChainsPanel ?? root?.Q<ChainsPanel>();
        }
    }
}
