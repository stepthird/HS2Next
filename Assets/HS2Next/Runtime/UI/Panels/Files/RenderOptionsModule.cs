// The UI options of the app's render settings (Phase 3.6 integrator): keeps
//   render.backgroundColor  ("" = the settings file's render.backgroundColor, else "#RRGGBB") → RenderOptions.backgroundColor
//                           (the view's clear colour; the scene panel's "Clear colour…" opens the options at this row)
//   render.sceneShaderTime  (all / captures / off) → SceneShaderTime.Scope (the shader time of the global pause)
//   render.mosaicWide       (bool, default on) → MosaicWide.Enabled (the wide screen-space mosaic, 5.M)
//   7.4a: render.aa, taaQuality, grading, ambient, lightFalloff, shadowDistance, ssr (bool → "on" / "off") → the RenderOptions
//                           member of the same name, once set in the options (OptionDefs.RenderFileKeys): until then, and
//                           after their ↺ removes the value, the settings file's value (taken before any option applied)
// in step with the options at UI start and on every change. The bridge (app.options render, scene.pause {shaderTime}) can
// still change both at run time without touching the options.
using HS2Next.UI.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HS2Next.UI.Panels
{
    public sealed class RenderOptionsModule : IUiModule
    {
        public int Order => 126;

        /// <summary>The settings file's clear colour (taken before the option first applies; "" restores it).</summary>
        static Color? fileColour;
        /// <summary>The settings file's render values (RenderOptions.ToJson, taken before the options first apply).</summary>
        static JObject fileValues;

        /// <summary>The render values of the settings file, as RenderOptions held them before an option applied (tests; a copy).</summary>
        public static JObject SettingsFileValues => (JObject)fileValues?.DeepClone();

        public void Register(UiContext ctx)
        {
            if (ctx.Options == null) return;
            if (fileColour == null) fileColour = RenderOptions.BackgroundColor;
            if (fileValues == null) fileValues = RenderOptions.ToJson();
            Apply(ctx, OptionDefs.RenderBackgroundColor);
            Apply(ctx, OptionDefs.RenderSceneShaderTime);
            Apply(ctx, OptionDefs.RenderMosaicWide);
            ApplyRenderOptions(ctx);
            ctx.Options.Changed += k => Apply(ctx, k);
        }

        /// <summary>Applies every option of OptionDefs.RenderFileKeys to RenderOptions, as the UI start does (tests: after the
        /// settings file's values were applied again).</summary>
        public static void ApplyRenderOptions(UiContext ctx)
        {
            if (ctx?.Options == null) return;
            foreach (var k in OptionDefs.RenderFileKeys) Apply(ctx, k);
        }

        /// <summary>The colour an option value stands for ("" or unreadable = the settings file's colour).</summary>
        public static Color ColourOf(string value)
        {
            var c = fileColour ?? RenderOptions.BackgroundColor;
            if (!string.IsNullOrEmpty(value) && ColorUtility.TryParseHtmlString(value, out var p)) { c = p; c.a = 1f; }
            return c;
        }

        /// <summary>The RenderOptions value an option of OptionDefs.RenderFileKeys stands for: its own once set (a command line,
        /// options.json or the settings file's `ui` block), else the settings file's `render` value.</summary>
        public static JToken ValueOf(UiContext ctx, string key)
        {
            string name = key.Substring(key.IndexOf('.') + 1);
            var v = ctx.Options.Get(key, out string source);
            if (source == "default" || v == null) return fileValues?[name]?.DeepClone() ?? RenderOptions.ToJson()[name];
            if (key == OptionDefs.RenderSsr) return v is bool b && b ? "on" : "off";
            return JToken.FromObject(v);
        }

        static void Apply(UiContext ctx, string key)
        {
            if (key == OptionDefs.RenderBackgroundColor)
            {
                var c = ColourOf(ctx.Options.String(key));
                if (c == RenderOptions.BackgroundColor) return;
                try { RenderOptions.Apply(new JObject { ["backgroundColor"] = new JArray(c.r, c.g, c.b, c.a) }, "options"); }
                catch (System.FormatException e) { Debug.LogWarning("[ui] render.backgroundColor: " + e.Message); }
            }
            else if (key == OptionDefs.RenderSceneShaderTime)
            {
                if (SceneShaderTime.TryParseScope(ctx.Options.String(key), out var scope)) SceneShaderTime.Scope = scope;
            }
            else if (key == OptionDefs.RenderMosaicWide) MosaicWide.Enabled = ctx.Options.Bool(key);
            else if (OptionDefs.FollowsSettingsFile(key))
            {
                var t = ValueOf(ctx, key);
                if (t == null) return;
                // RenderOptions.Apply changes (and tells its owners) only what differs
                try { RenderOptions.Apply(new JObject { [key.Substring(key.IndexOf('.') + 1)] = t }, "options"); }
                catch (System.FormatException e) { Debug.LogWarning("[ui] " + key + ": " + e.Message); }
            }
        }
    }
}
