// The Scene panel's section «Wind» (18.1; Phase 7.4): after the screen effects, closed by default; the scene's wind as the hair physics
// panel shows it (ChainsWindView with the prefix scene-wind): the switch «Wind», speed, direction, up and down, gusts, gust interval, turbulence, swirl size, «Add the
// map's wind». Every write goes through StudioOps (one entry «Wind» a change or a drag).
// Element names: section-wind (the Foldout), scene-wind (the rows' root) and its rows (ChainsWindView).
using HS2Next.UI.Core;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public static class SceneWindSection
    {
        public const string Prefix = "scene-wind";

        /// <summary>The section's Foldout with the wind's rows (the schema's placeholder section gives the title).</summary>
        public static VisualElement Build(UiContext ctx, SchemaSection s)
        {
            var fo = InspectorUi.Section(s.LabelKey, false, "section-" + s.Id);
            fo.Add(new ChainsWindView(ctx, Prefix));
            return fo;
        }
    }
}
