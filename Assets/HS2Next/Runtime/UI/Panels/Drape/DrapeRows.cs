// The value rows of the Drape panel: one value of the panel's garment each, as cloth.set takes it, shown in the unit the panel uses (cm and mm of HS2's scale, per cent). A
// number's drag is one UI edit with a merge key: each step writes the value, the release commits («Cloth», one entry), Esc gives it up and the value is back. A row's default
// button goes back to the value's default and is greyed there. (7.3) A number row may run an action after a release that changed it («Loosen» lets the garment fall).
// Element names: drape-field-<value> (unless the panel names a row itself).
using System;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Binding;
using HS2Next.UI.Core;
using HS2Next.UI.Widgets;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    /// <summary>A row that shows one value of the panel's garment. Element name: drape-field-&lt;value&gt;.</summary>
    public abstract class DrapeRow : VisualElement
    {
        protected readonly UiContext Ctx;
        protected readonly DrapePanel Panel;
        /// <summary>The value's name (ClothValues' names: `shrink`, `maxDistance`, `doubleSided`).</summary>
        public readonly string Value;

        protected DrapeRow(UiContext ctx, DrapePanel panel, string value)
        {
            Ctx = ctx;
            Panel = panel;
            Value = value;
            name = "drape-field-" + value;
            AddToClassList("hs-drape__row");
        }

        protected OpResult Write(JToken value, string mergeKey = null)
        {
            var key = Panel.Garment;
            if (key == null) return null;
            var r = Ctx.ShowResult(DrapeCalls.SetValue(Ctx, Panel.Node, key.Value, Value, value, mergeKey));
            Panel.MarkDirty();
            return r;
        }

        /// <summary>Shows the value as it acts.</summary>
        public abstract void Show(ClothPartValues v);
    }

    /// <summary>A number of the garment's values, a slider over its range in the panel's unit (shown = value x scale).</summary>
    public sealed class DrapeNumberRow : DrapeRow
    {
        static int drags;

        readonly Func<ClothPartValues, float> get;
        readonly Func<float, JToken> make;
        readonly Action released;
        readonly double scale, fallback;
        UiEdit edit;
        string key;
        double began;

        public NumberSlider Slider { get; }

        /// <param name="get">The value as it acts.</param>
        /// <param name="scale">Shown = value x scale (cm: 10, mm: 100, per cent: 100).</param>
        /// <param name="sliderMax">The slider's end in the shown unit; a typed value reaches the value's whole range.</param>
        /// <param name="make">The value written for a shown number (null: the number itself).</param>
        /// <param name="released">(7.3) Runs after a release that changed the value (the end of a drag that moved it, a typed value, the default button): «Loosen» lets
        /// the garment fall.</param>
        public DrapeNumberRow(UiContext ctx, DrapePanel panel, string value, string labelKey, Func<ClothPartValues, float> get, double scale = 1, double? sliderMax = null,
            string format = "0.###", Func<float, JToken> make = null, Action released = null) : base(ctx, panel, value)
        {
            this.get = get;
            this.scale = scale;
            this.make = make;
            this.released = released;
            var row = ClothValues.Row(value);
            double min = (row?.Min ?? 0) * scale, max = (row?.Max ?? 1) * scale;
            Slider = new NumberSlider(L10n.Get(labelKey), min, sliderMax ?? max) { TypedMin = min, TypedMax = max, Format = format };
            Loc.Bind(Slider.LabelElement, labelKey);
            fallback = DefaultShown(row, scale);
            Slider.DefaultValue = () => fallback;
            Slider.Edited += Edited;
            Add(Slider);
        }

        static double DefaultShown(ClothValueRow row, double scale)
        {
            var d = row?.Default;
            if (d is JArray a && a.Count > 0) return (float)a[0] * scale;
            return d != null && (d.Type == JTokenType.Float || d.Type == JTokenType.Integer) ? (float)d * scale : 0;
        }

        JToken Token(double shown)
        {
            float v = (float)(shown / scale);
            return make != null ? make(v) : new JValue(v);
        }

        void Edited(EditPhase phase, double v)
        {
            switch (phase)
            {
                case EditPhase.Begin:
                    key = "ui.drape/" + Panel.Node + "/" + Value + "/" + ++drags;
                    began = v;
                    edit = Ctx.BeginEdit(OpLabels.Cloth, key);
                    edit.Ended += _ => Panel.MarkDirty();
                    break;
                case EditPhase.Preview:
                    if (edit == null || !edit.IsOpen) return;   // Esc took the drag back: a late step writes nothing
                    Write(Token(v), key);
                    break;
                case EditPhase.End:
                    var e = edit;
                    edit = null;
                    if (e != null && e.IsOpen)
                    {
                        var r = Ctx.ShowResult(e.Commit());
                        if (released != null && r != null && r.Ok && Math.Abs(v - began) > 1e-9) released();   // (7.3) a release that changed the value
                    }
                    Panel.MarkDirty();   // also after Esc: the slider shows the document again
                    break;
                case EditPhase.Typed:
                    if (Write(Token(v), "ui.typed/drape/" + Panel.Node + "/" + Value)?.Ok == true) released?.Invoke();
                    break;
                default:
                    if (Write(Token(v))?.Ok == true) released?.Invoke();
                    break;
            }
        }

        public override void Show(ClothPartValues values)
        {
            double v = get(values) * scale;
            if (!Slider.Dragging) Slider.SetDisplay(v, false);
            Slider.ResetButton.SetEnabled(Math.Abs(v - fallback) > 1e-6 * Math.Max(1, scale));
        }
    }

    /// <summary>A switch of the garment's values, with its default button; <c>write</c> replaces cloth.set for a switch with an operation of its own.</summary>
    public sealed class DrapeSwitchRow : DrapeRow
    {
        readonly Func<ClothPartValues, bool> get;
        readonly Func<bool, OpResult> write;
        readonly Func<bool, JToken> make;
        readonly bool fallback;
        readonly Button reset;

        public Toggle Toggle { get; }

        public DrapeSwitchRow(UiContext ctx, DrapePanel panel, string value, string labelKey, Func<ClothPartValues, bool> get, Func<bool, JToken> make = null,
            Func<bool, OpResult> write = null, string noteKey = null) : base(ctx, panel, value)
        {
            this.get = get;
            this.make = make;
            this.write = write;
            var d = ClothValues.Row(value)?.Default;
            fallback = make != null ? JToken.DeepEquals(make(true), d) : d != null && d.Type == JTokenType.Boolean && (bool)d;
            style.flexDirection = FlexDirection.Row;
            Toggle = new Toggle { name = "toggle" };
            Loc.Bind(Toggle, labelKey, (e, s) => ((Toggle)e).label = s);
            Toggle.AddToClassList("hs-drape__grow");
            Toggle.RegisterValueChangedCallback(e => { if (e.target == Toggle) Set(e.newValue); });
            Add(Toggle);
            if (noteKey != null)
            {
                var note = Loc.Label(noteKey);
                note.name = "note";
                note.AddToClassList("hs-drape__note");
                Add(note);
            }
            reset = DrapePanel.ResetButton(() => Set(fallback));
            Add(reset);
        }

        void Set(bool on)
        {
            if (write != null)
            {
                Ctx.ShowResult(write(on));
                Panel.MarkDirty();
                return;
            }
            Write(make != null ? make(on) : new JValue(on));
        }

        public override void Show(ClothPartValues values)
        {
            bool v = get(values);
            Toggle.SetValueWithoutNotify(v);
            reset.SetEnabled(v != fallback);
        }
    }
}
