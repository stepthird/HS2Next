// The drape tools in the Studio UI: the panel "drape" (default region bottom) and the action drape.panel (View menu, unbound), which opens the panel's region with the panel
// shown, or collapses it when it is the shown panel. As the Constraints, Wet and stains, Ragdoll, Chara to Item and Scene scripts panels, the panel appears only when asked
// for (LazyPanel): it is registered at start only when layout.json already lists it, otherwise by its first action, so that the bottom region stays collapsed until the
// user opens it. The section «Cloth» of the character's State tab (DrapeSection) opens it too. The style sheet serves the panel and the section.
using HS2Next.UI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public sealed class DrapeUiModule : IUiModule
    {
        public const string PanelId = "drape";
        public const string TitleKey = "panel.drape";
        public const string StyleResource = "UI/Drape/drape";

        public int Order => 52;

        static readonly LazyPanel lazy = new LazyPanel(PanelId, TitleKey, c => new DrapePanel(c));
        static StyleSheet sheet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => lazy.Reset();

        public void Register(UiContext ctx) => lazy.Register(ctx, ActionIds.DrapePanel);

        /// <summary>The style sheet of the panel and the section, on <paramref name="el"/>.</summary>
        internal static void Style(VisualElement el)
        {
            sheet ??= Resources.Load<StyleSheet>(StyleResource);
            if (sheet != null && !el.styleSheets.Contains(sheet)) el.styleSheets.Add(sheet);
        }

        /// <summary>The panel is the shown tab of an open region.</summary>
        public static bool PanelShown(UiContext ctx) => lazy.Shown(ctx);

        /// <summary>Shows the panel and returns it (null without a shell).</summary>
        public static DrapePanel Show(UiContext ctx) => lazy.Show(ctx)?.Q<DrapePanel>();
    }
}
