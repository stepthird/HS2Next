// The value rows of the hair physics panel and of the wind: one value each, a slider over its range in the unit the row shows (the live values as multipliers, the
// speeds in m/s, the swirl size in cm). A drag is one UI edit with a merge key: each step writes the value, the release commits (one entry), Esc gives it up and the
// value is back. A typed value is one entry; the row's ↺ writes null (the value's default). A switch row writes on a change (one entry).
// Element names: the row's own name (chains-value-<name>, <prefix>-<name>); its slider, field and ↺ keep NumberSlider's (slider, field, reset).
using System;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Binding;
using HS2Next.UI.Core;
using HS2Next.UI.Widgets;
using Newtonsoft.Json.Linq;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    /// <summary>A number row: shown = value x scale; <c>write</c> sends one value (null = the default) with a merge key or none.</summary>
    public sealed class ChainsNumberRow : VisualElement
    {
        static int drags;

        readonly UiContext ctx;
        readonly string label;
        readonly double scale, fallback;
        readonly Func<string, JToken, string, OpResult> write;
        readonly Action changed;
        UiEdit edit;
        string key;

        /// <summary>The value's name (ClothValues' names).</summary>
        public readonly string Value;
        public NumberSlider Slider { get; }

        /// <param name="ctx">The UI.</param>
        /// <param name="name">The element's name.</param>
        /// <param name="value">The value's name.</param>
        /// <param name="labelKey">The row's label.</param>
        /// <param name="min">The value's lower limit (in the value's own unit).</param>
        /// <param name="max">Its upper limit.</param>
        /// <param name="def">Its default.</param>
        /// <param name="scale">Shown = value x scale.</param>
        /// <param name="format">The shown number's format.</param>
        /// <param name="historyLabel">The entry's label of a drag («Hair physics», «Wind»).</param>
        /// <param name="write">Writes (name, value or null, merge key).</param>
        /// <param name="changed">Runs after a write (the owner reads again).</param>
        /// <param name="sliderMin">The slider's start in the shown unit (null: the value's lower limit); a typed value reaches the whole range.</param>
        /// <param name="sliderMax">The slider's end in the shown unit (null: the value's upper limit).</param>
        public ChainsNumberRow(UiContext ctx, string name, string value, string labelKey, double min, double max, double def, double scale, string format, string historyLabel,
            Func<string, JToken, string, OpResult> write, Action changed, double? sliderMin = null, double? sliderMax = null)
        {
            this.ctx = ctx;
            this.name = name;
            Value = value;
            this.scale = scale;
            this.write = write;
            this.changed = changed;
            label = historyLabel;
            AddToClassList("hs-drape__row");
            Slider = new NumberSlider(L10n.Get(labelKey), sliderMin ?? min * scale, sliderMax ?? max * scale) { TypedMin = min * scale, TypedMax = max * scale, Format = format };
            Loc.Bind(Slider.LabelElement, labelKey);
            fallback = def * scale;
            Slider.DefaultValue = () => fallback;
            Slider.Edited += Edited;
            Add(Slider);
        }

        /// <summary>The token written for a shown number.</summary>
        JToken Token(double shown) => new JValue((float)(shown / scale));

        void Edited(EditPhase phase, double v)
        {
            switch (phase)
            {
                case EditPhase.Begin:
                    key = "ui.chains/" + name + "/" + ++drags;
                    edit = ctx.BeginEdit(label, key);
                    edit.Ended += _ => changed?.Invoke();
                    break;
                case EditPhase.Preview:
                    if (edit == null || !edit.IsOpen) return;   // Esc took the drag back: a late step writes nothing
                    ctx.ShowResult(write(Value, Token(v), key));
                    break;
                case EditPhase.End:
                    var e = edit;
                    edit = null;
                    if (e != null && e.IsOpen) ctx.ShowResult(e.Commit());
                    changed?.Invoke();   // also after Esc: the slider shows the document again
                    break;
                case EditPhase.Typed:
                    ctx.ShowResult(write(Value, Token(v), "ui.typed/chains/" + name));
                    changed?.Invoke();
                    break;
                default:
                    // ↺ (and a click that is no drag): the default as null, so the member leaves the document
                    ctx.ShowResult(write(Value, Math.Abs(v - fallback) < 1e-9 ? null : Token(v), null));
                    changed?.Invoke();
                    break;
            }
        }

        /// <summary>Shows the value as it acts (in the value's own unit).</summary>
        public void Show(double value)
        {
            double v = value * scale;
            if (!Slider.Dragging) Slider.SetDisplay(v, false);
            Slider.ResetButton.SetEnabled(Math.Abs(v - fallback) > 1e-6 * Math.Max(1, scale));
        }
    }

    /// <summary>A switch row: a toggle that writes its value on a change.</summary>
    public sealed class ChainsSwitchRow : VisualElement
    {
        readonly UiContext ctx;
        readonly Func<string, JToken, string, OpResult> write;
        readonly Action changed;

        public readonly string Value;
        public Toggle Toggle { get; }

        public ChainsSwitchRow(UiContext ctx, string name, string value, string labelKey, Func<string, JToken, string, OpResult> write, Action changed)
        {
            this.ctx = ctx;
            this.name = name;
            Value = value;
            this.write = write;
            this.changed = changed;
            AddToClassList("hs-drape__row");
            Toggle = new Toggle { name = "toggle" };
            Loc.Bind(Toggle, labelKey, (e, s) => ((Toggle)e).label = s);
            Toggle.RegisterValueChangedCallback(e =>
            {
                if (e.target != Toggle) return;
                ctx.ShowResult(write(Value, new JValue(e.newValue), null));
                changed?.Invoke();
            });
            Add(Toggle);
        }

        public void Show(bool on) => Toggle.SetValueWithoutNotify(on);
    }
}
