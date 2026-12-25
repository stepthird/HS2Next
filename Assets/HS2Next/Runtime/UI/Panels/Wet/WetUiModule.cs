// Wet and stains in the Studio UI: the panel "wet" (default region bottom) and the action wet.panel (View menu, unbound), which opens the panel's region with the
// panel shown, or collapses it when it is the shown panel. The panel appears only when asked for (LazyPanel).
using HS2Next.UI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public sealed class WetUiModule : IUiModule
    {
        public const string PanelId = "wet";
        public const string TitleKey = "panel.wet";
        public const string StyleResource = "UI/Wet/wet";

        public int Order => 47;

        static readonly LazyPanel lazy = new LazyPanel(PanelId, TitleKey, c => new WetPanel(c));
        static StyleSheet sheet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lazy.Reset();
        }

        public void Register(UiContext ctx) => lazy.Register(ctx, ActionIds.WetPanel);

        /// <summary>The style sheet of the panel and the section, on <paramref name="el"/>.</summary>
        internal static void Style(VisualElement el)
        {
            sheet ??= Resources.Load<StyleSheet>(StyleResource);
            if (sheet != null && !el.styleSheets.Contains(sheet)) el.styleSheets.Add(sheet);
        }

        /// <summary>Registers the panel (default region bottom) when it is not registered yet.</summary>
        public static void EnsurePanel(UiContext ctx) => lazy.Ensure(ctx);

        /// <summary>The panel is the shown tab of an open region.</summary>
        public static bool PanelShown(UiContext ctx) => lazy.Shown(ctx);

        /// <summary>wet.panel: shows the panel, or collapses the region when the panel is its shown tab. True when the panel is shown afterwards.</summary>
        public static bool TogglePanel(UiContext ctx) => lazy.Toggle(ctx);

        /// <summary>Shows the panel and returns it (null without a shell).</summary>
        public static WetPanel Show(UiContext ctx) => lazy.Show(ctx)?.Q<WetPanel>();
    }
}
