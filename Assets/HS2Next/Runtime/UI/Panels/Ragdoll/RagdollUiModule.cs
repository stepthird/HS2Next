// The ragdoll in the Studio UI: the panel "ragdoll" (default region bottom), the action ragdoll.panel (View menu, unbound), which opens the panel's region with the panel shown, or collapses it
// when it is the shown panel, and the options studio.blood, studio.shotHoles and studio.shotHoleSize (7.3a: the runtime's shot holes). The panel appears only when asked for (LazyPanel).
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public sealed class RagdollUiModule : IUiModule
    {
        public const string PanelId = "ragdoll";
        public const string TitleKey = "panel.ragdoll";
        public const string StyleResource = "UI/Ragdoll/ragdoll";

        public int Order => 48;

        static readonly LazyPanel lazy = new LazyPanel(PanelId, TitleKey, c => new RagdollPanel(c));
        static StyleSheet sheet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lazy.Reset();
        }

        public void Register(UiContext ctx)
        {
            lazy.Register(ctx, ActionIds.RagdollPanel);
            if (ctx.Options == null) return;
            RagdollFx.ShowBlood = ctx.Options.Bool(OptionDefs.StudioBlood);
            ctx.Options.Changed += k => { if (k == OptionDefs.StudioBlood) RagdollFx.ShowBlood = ctx.Options.Bool(k); };
            // Phase 7.3a: shots make holes in clothes (studio.shotHoles) of studio.shotHoleSize millimetres (1 mm = 0.01 units)
            ShotHoles(ctx);
            ctx.Options.Changed += k => { if (k == OptionDefs.StudioShotHoles || k == OptionDefs.StudioShotHoleSize) ShotHoles(ctx); };
        }

        /// <summary>The shot holes' two options into the runtime (Phase 7.3a): on or off, and the radius in units from the option's millimetres.</summary>
        static void ShotHoles(UiContext ctx)
        {
            ClothShotHoles.On = ctx.Options.Bool(OptionDefs.StudioShotHoles);
            // mm / 100f, not mm * 0.01f: 5 mm must give exactly the static's default 0.05f (5 x 0.01f is one ulp under it, so a shot hole's radius
            // differed by an ulp between a session with this module and one without)
            ClothShotHoles.Size = ctx.Options.Float(OptionDefs.StudioShotHoleSize) / 100f;
        }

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

        /// <summary>ragdoll.panel: shows the panel, or collapses the region when the panel is its shown tab. True when the panel is shown afterwards.</summary>
        public static bool TogglePanel(UiContext ctx) => lazy.Toggle(ctx);

        /// <summary>Shows the panel and returns it (null without a shell).</summary>
        public static RagdollPanel Show(UiContext ctx) => lazy.Show(ctx)?.Q<RagdollPanel>();
    }
}
