// The Drape panel's section «Tear look» (Phase 7.3a), right after «Undress, tear, grab» and open by default, for the panel's
// character (the primary one) and its chosen garment, cloth or not (a shot may hole any worn garment):
//   the weak-point line   what the garment cannot show and why: a shader that cannot draw the frayed look, the substitute shader (URP/Lit), a mesh that cannot be
//                         read, back faces hidden («Double-sided» shows the inside through tears), 64 small holes (new ones merge); hidden when nothing is to say
//   small holes           «Small holes: n / 64» and «Remove small holes» (one entry «Mend tears»)
//   «Show the frayed look»  a switch (one entry «Tear look»)
//   eight sliders         «Fray width (mm)» 0-30, «Threads (%)» 0-100, «Thread spacing (mm)» 0.2-5, «Thread length spread (%)» 0-100, «Raggedness (mm)» 0-15,
//                         «Ragged size (mm)» 1-100, «Edge colour» -100-100 (left darker, right lighter), «Edge band (mm)» 0-5: a drag is one entry «Tear look» at
//                         the release and each of its steps writes the value, so the garment redraws while the slider moves; a typed value merges with the
//                         previous typed one of the same row; ↺ goes back to «Bold»'s value
//   «Fray the hems»       a switch (one entry «Tear look»)
//   presets               «Bold» (the default, reads at a full-length view) and «Fine» (for close-ups): the eight values in one entry each; «Same look for all
//                         garments of {0}» copies the garment's values to every other worn garment of the character (one entry)
//   a hint                what the section is for
// While the section is open on a shown panel the view marks the garment's small holes with dots (never in a capture). Everything edits through StudioOps (the
// panel works with the bridge off); the section reads only from the panel's reads (four times a second while the panel is shown). Element names: drape-look-body,
// drape-look-weak, drape-look-holes, drape-look-remove-holes, drape-look-on, drape-look-<value> (a slider row: "slider", "field", "reset"), drape-look-frayHems,
// drape-look-bold, drape-look-fine, drape-look-same, drape-look-hint.
using System;
using System.Collections.Generic;
using System.Globalization;
using HS2Next.Api.Unity;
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
    /// <summary>(7.3a) The Drape panel's section «Tear look». Element name: drape-look-body.</summary>
    public sealed class DrapeLookSection : VisualElement
    {
        /// <summary>The look values shown on a slider are this times the value (mm of HS2's scale and per cent alike).</summary>
        public const double Scale = 100;
        /// <summary>The small holes a garment holds at most (more merge with the nearest).</summary>
        public const int HolesMax = ClothLimits.MaxHoles;
        /// <summary>The label class of the warning colour (components.uss: `.hs-root .unity-label.hs-text--warning`).</summary>
        public const string WarningClass = "hs-text--warning";
        /// <summary>The weak-point line's keys.</summary>
        public const string WeakShader = "drape.look.weak.shader", WeakSubstitute = "drape.look.weak.substitute", WeakBackCull = "drape.look.weak.backCull",
            WeakUnreadable = "drape.look.weak.unreadable", WeakFull = "drape.look.weak.full";

        /// <summary>One slider of a look value: its value name, label key, the shown range's format.</summary>
        internal sealed class Spec
        {
            public string Value, Key, Format, Tip;
            public Func<ClothLookValues, float> Get;
        }

        static readonly Spec[] specs =
        {
            new Spec { Value = ClothValues.FrayWidth, Key = "drape.look.frayWidth", Format = "0.#", Get = v => v.FrayWidth },
            new Spec { Value = ClothValues.Threads, Key = "drape.look.threads", Format = "0", Get = v => v.Threads },
            new Spec { Value = ClothValues.ThreadPitch, Key = "drape.look.threadPitch", Format = "0.##", Get = v => v.ThreadPitch },
            new Spec { Value = ClothValues.ThreadLength, Key = "drape.look.threadLength", Format = "0", Get = v => v.ThreadLength },
            new Spec { Value = ClothValues.Ragged, Key = "drape.look.ragged", Format = "0.#", Get = v => v.Ragged },
            new Spec { Value = ClothValues.RaggedSize, Key = "drape.look.raggedSize", Format = "0.#", Get = v => v.RaggedSize },
            new Spec { Value = ClothValues.EdgeTint, Key = "drape.look.edgeTint", Format = "0", Tip = "drape.look.edgeTint.tip", Get = v => v.EdgeTint },
            new Spec { Value = ClothValues.EdgeBand, Key = "drape.look.edgeBand", Format = "0.##", Get = v => v.EdgeBand },
        };

        /// <summary>A look value's slider row. Element name: drape-look-&lt;value&gt;.</summary>
        public sealed class SliderRow : VisualElement
        {
            static int drags;
            readonly DrapeLookSection owner;
            readonly Spec spec;
            readonly double fallback;
            UiEdit edit;
            string key;

            public NumberSlider Slider { get; }
            /// <summary>The look value's name (ClothValues: frayWidth, threads, ...).</summary>
            public string Value => spec.Value;

            internal SliderRow(DrapeLookSection owner, Spec spec)
            {
                this.owner = owner;
                this.spec = spec;
                name = "drape-look-" + spec.Value;
                AddToClassList("hs-drape__row");
                var row = ClothValues.Row(spec.Value);
                double min = (row?.Min ?? 0) * Scale, max = (row?.Max ?? 1) * Scale;
                Slider = new NumberSlider(L10n.Get(spec.Key), min, max) { TypedMin = min, TypedMax = max, Format = spec.Format };
                Loc.Bind(Slider.LabelElement, spec.Key);
                if (spec.Tip != null) Loc.Tooltip(Slider, spec.Tip);
                fallback = (row?.Default != null && (row.Default.Type == JTokenType.Float || row.Default.Type == JTokenType.Integer) ? (float)row.Default : 0f) * Scale;
                Slider.DefaultValue = () => fallback;
                Slider.Edited += Edited;
                Add(Slider);
            }

            static JObject Token(string value, double shown) => new JObject { [value] = (float)Math.Round(shown / Scale, 6) };

            void Edited(EditPhase phase, double v)
            {
                var ctx = owner.ctx;
                var p = owner.panel;
                switch (phase)
                {
                    case EditPhase.Begin:
                        key = "ui.drape-look/" + p.Node + "/" + spec.Value + "/" + ++drags;
                        edit = ctx.BeginEdit(OpLabels.ClothLook, key);
                        edit.Ended += _ => p.MarkDirty();
                        break;
                    case EditPhase.Preview:
                        if (edit == null || !edit.IsOpen) return;   // Esc took the drag back: a late step writes nothing
                        owner.Write(Token(spec.Value, v), key);
                        break;
                    case EditPhase.End:
                        var e = edit;
                        edit = null;
                        if (e != null && e.IsOpen) ctx.ShowResult(e.Commit());
                        p.MarkDirty();   // also after Esc: the slider shows the document again
                        break;
                    case EditPhase.Typed:
                        owner.Write(Token(spec.Value, v), "ui.typed/drape-look/" + p.Node + "/" + spec.Value);
                        break;
                    default:
                        owner.Write(Token(spec.Value, v));
                        break;
                }
            }

            internal void Show(ClothLookValues values)
            {
                double v = spec.Get(values) * Scale;
                if (!Slider.Dragging) Slider.SetDisplay(v, false);
                Slider.ResetButton.SetEnabled(Math.Abs(v - fallback) > 1e-4);
            }
        }

        readonly UiContext ctx;
        readonly DrapePanel panel;
        readonly Label weak, holes, hint;
        readonly Button removeHoles, bold, fine, same;
        readonly Toggle on, frayHems;
        readonly List<SliderRow> sliders = new List<SliderRow>();
        string weakShown, holesShown, sameShown;

        /// <summary>The garment's look as last read (tests), or null.</summary>
        public UndressLookRow Row { get; private set; }
        /// <summary>The slider rows (tests).</summary>
        public IReadOnlyList<SliderRow> Sliders => sliders;
        /// <summary>The weak-point line now ("" when hidden).</summary>
        public string WeakText => weakShown ?? "";
        /// <summary>Reads of the garment's look so far (tests: none while the panel is hidden).</summary>
        public int Reads { get; private set; }
        /// <summary>The small holes' dots the last view frame drew (never in a capture).</summary>
        public int DrawnDots { get; private set; }

        public DrapeLookSection(UiContext ctx, DrapePanel panel)
        {
            this.ctx = ctx;
            this.panel = panel;
            name = "drape-look-body";
            RegisterCallback<AttachToPanelEvent>(_ => { ctx.Tools.ViewDraw -= DrawDots; ctx.Tools.ViewDraw += DrawDots; });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                ctx.Tools.ViewDraw -= DrawDots;
                // the bake mesh of a garment that is not cloth: made again at the next read after an attach
                if (baked)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(baked);
                    else UnityEngine.Object.DestroyImmediate(baked);
                }
                baked = null;
            });

            // the weak-point line first, where it is seen
            weak = new Label { name = "drape-look-weak" };
            weak.AddToClassList("hs-drape__status");
            weak.AddToClassList(WarningClass);   // the warning colour (it beats `.hs-root .unity-label` as a label state)
            weak.style.display = DisplayStyle.None;
            Add(weak);

            // small holes
            var holesBar = Bar("drape-look-holes-bar");
            holes = new Label { name = "drape-look-holes" };
            holes.AddToClassList("hs-drape__grow");
            holesBar.Add(holes);
            removeHoles = Btn(holesBar, "drape-look-remove-holes", "drape.look.removeHoles", () => OnGarment(k => DrapeCalls.ClearHoles(ctx, panel.Node, k)));
            Add(holesBar);

            // the switch, the sliders, the hems
            on = Switch(this, "drape-look-on", "drape.look.on", v => OnGarment(k => DrapeCalls.LookOn(ctx, panel.Node, k, v)));
            foreach (var s in specs)
            {
                var row = new SliderRow(this, s);
                sliders.Add(row);
                Add(row);
            }
            frayHems = Switch(this, "drape-look-frayHems", "drape.look.frayHems", v => Write(new JObject { [ClothValues.FrayHems] = v }));

            // the presets and the copy
            var presets = Bar("drape-look-presets");
            bold = Btn(presets, "drape-look-bold", "drape.look.bold", () => OnGarment(k => DrapeCalls.LookPreset(ctx, panel.Node, k, ClothValues.PresetBold)));
            Loc.Tooltip(bold, "drape.look.bold.tip");
            fine = Btn(presets, "drape-look-fine", "drape.look.fine", () => OnGarment(k => DrapeCalls.LookPreset(ctx, panel.Node, k, ClothValues.PresetFine)));
            Loc.Tooltip(fine, "drape.look.fine.tip");
            Add(presets);
            var copyBar = Bar("drape-look-copy-bar");
            same = new Button(() => OnGarment(k => DrapeCalls.LookCopy(ctx, panel.Node, k))) { name = "drape-look-same" };
            copyBar.Add(same);
            Add(copyBar);

            hint = Loc.Label("drape.look.hint");
            hint.name = "drape-look-hint";
            hint.AddToClassList("hs-drape__status");
            Add(hint);
        }

        // ------------------------------------------------------------ pieces

        static VisualElement Bar(string id)
        {
            var b = new VisualElement { name = id };
            b.AddToClassList("hs-drape__bar");
            return b;
        }

        static Button Btn(VisualElement parent, string id, string key, Action click)
        {
            var b = Loc.Button(key, click);
            b.name = id;
            parent.Add(b);
            return b;
        }

        static Toggle Switch(VisualElement parent, string id, string key, Action<bool> changed)
        {
            var t = new Toggle { name = id };
            Loc.Bind(t, key, (e, s) => ((Toggle)e).label = s);
            t.RegisterValueChangedCallback(e => { if (e.target == t) changed(e.newValue); });
            parent.Add(t);
            return t;
        }

        static void SetShown(VisualElement e, bool shown)
        {
            var d = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != d) e.style.display = d;
        }

        void Apply(OpResult r)
        {
            if (r == null) return;
            ctx.ShowResult(r);
            if (!r.Ok && panel.Node != null) DrapeUndress.Note(panel.Node, null, r.Message ?? r.Code);
            panel.MarkDirty();
        }

        void OnGarment(Func<ClothGarmentKey, OpResult> op)
        {
            if (panel.Node == null || !panel.Garment.HasValue) return;
            Apply(op(panel.Garment.Value));
        }

        /// <summary>Look values of the chosen garment (one entry «Tear look», or a step of a drag with its merge key).</summary>
        void Write(JObject values, string mergeKey = null)
        {
            if (panel.Node == null || !panel.Garment.HasValue) return;
            var r = DrapeCalls.Look(ctx, panel.Node, panel.Garment.Value, values, mergeKey);
            ctx.ShowResult(r);
            if (r != null && !r.Ok) DrapeUndress.Note(panel.Node, null, r.Message ?? r.Code);
            if (mergeKey == null || !mergeKey.StartsWith("ui.drape-look/", StringComparison.Ordinal)) panel.MarkDirty();
        }

        // ------------------------------------------------------------ reading

        /// <summary>The panel's read four times a second while it is shown: the garment's look as it acts now.</summary>
        public void Read(DrapeGarmentRow garment)
        {
            string node = panel.Node;
            var key = panel.Garment;
            Reads++;
            var row = node != null && key.HasValue && garment != null ? DrapeCalls.LookRow(ctx, node, key.Value) : null;
            Row = row;
            bool has = row != null;
            var v = row?.Values ?? new ClothLookValues();
            on.SetValueWithoutNotify(v.Look);
            frayHems.SetValueWithoutNotify(v.FrayHems);
            foreach (var s in sliders) s.Show(v);
            on.SetEnabled(has);
            frayHems.SetEnabled(has);
            foreach (var s in sliders) s.SetEnabled(has);
            bold.SetEnabled(has);
            fine.SetEnabled(has);
            int count = row?.Holes?.Count ?? 0;
            string ht = ctx.L10n.Format("drape.look.holes", count.ToString(CultureInfo.InvariantCulture));
            if (ht != holesShown) holes.text = holesShown = ht;
            removeHoles.SetEnabled(count > 0);
            string st = ctx.L10n.Format("drape.look.sameForAll", node == null ? "" : DrapeUndress.NodeName(ctx, node));
            if (st != sameShown) same.text = sameShown = st;
            same.SetEnabled(has);
            ReadWeak(row, key);
            ReadDots(node, key, row);
        }

        // the weak points of the chosen garment (spec 7.8), one line each; nothing to say: hidden
        void ReadWeak(UndressLookRow row, ClothGarmentKey? key)
        {
            var lines = new List<string>();
            string r = key?.Renderer ?? "?";
            if (row != null)
            {
                if (row.Mark == ClothFindings.LookShader) lines.Add(ctx.L10n.Format(WeakShader, r));
                if (row.Mark == ClothFindings.LookSubstitute) lines.Add(ctx.L10n.Format(WeakSubstitute, r));
                if (row.Mark == ClothFindings.LookUnreadable || !row.Readable) lines.Add(ctx.L10n.Format(WeakUnreadable, r));
                if (row.BackCulled) lines.Add(ctx.L10n.Format(WeakBackCull, r));
                if ((row.Holes?.Count ?? 0) >= HolesMax) lines.Add(ctx.L10n.Format(WeakFull, r));
            }
            string t = string.Join("\n", lines);
            if (t == weakShown) return;
            weakShown = t;
            weak.text = t;
            SetShown(weak, t.Length > 0);
        }

        // ------------------------------------------------------------ the small holes' dots (view only)

        readonly List<Vector3> dots = new List<Vector3>();
        int[] dotVertex = Array.Empty<int>();
        string dotsFor;
        Mesh baked;
        readonly List<Vector3> bakedVerts = new List<Vector3>();
        Vector3[] world = Array.Empty<Vector3>();
        float dotsUntil;

        /// <summary>The dots of the chosen garment's small holes where the garment stands now: each hole at its nearest render vertex (rest space), that vertex where
        /// it is drawn now (a cloth garment's particle; a garment that is not cloth baked at this read).</summary>
        void ReadDots(string node, ClothGarmentKey? key, UndressLookRow row)
        {
            dots.Clear();
            if (node == null || !key.HasValue || row == null || row.Holes == null || row.Holes.Count == 0 || !SectionOpen()) return;
            var cp = DrapeCalls.Part(ctx);
            var look = cp?.CharaState(node)?.Look?.RowOf(key.Value);
            if (cp == null || look == null) return;
            string sig = key.Value.Part + "|" + key.Value.Renderer + "|" + (look.Instance != null) + "|" + row.Holes.Count + "|"
                + (row.Holes.Count > 0 ? row.Holes[row.Holes.Count - 1].At.X.ToString("R", CultureInfo.InvariantCulture) : "");
            if (sig != dotsFor)
            {
                dotsFor = sig;
                float[] rest = null;
                if (look.Instance != null) rest = cp.SourceMesh(node, key.Value)?.Positions;
                else if (look.LookCopy != null && look.LookCopy.isReadable)
                {
                    var vs = look.LookCopy.vertices;
                    rest = new float[vs.Length * 3];
                    for (int i = 0; i < vs.Length; i++) { rest[3 * i] = vs[i].x; rest[3 * i + 1] = vs[i].y; rest[3 * i + 2] = vs[i].z; }
                }
                dotVertex = new int[row.Holes.Count];
                for (int h = 0; h < row.Holes.Count; h++) dotVertex[h] = Nearest(rest, row.Holes[h].At);
            }
            if (look.Instance != null)
            {
                var map = cp.ParticleOfVertex(node, key.Value);
                int n = cp.Instance(node, key.Value)?.Particles ?? 0;
                if (map == null || n == 0) return;
                if (world.Length < n) world = new Vector3[n];
                n = cp.WorldNow(node, key.Value, world);
                foreach (int v in dotVertex)
                    if (v >= 0 && v < map.Length && map[v] >= 0 && map[v] < n) dots.Add(world[map[v]]);
            }
            else if (look.Smr)
            {
                if (!baked) baked = new Mesh { name = "drape look bake" };
                look.Smr.BakeMesh(baked, false);
                baked.GetVertices(bakedVerts);
                var m = look.Smr.transform.localToWorldMatrix;
                foreach (int v in dotVertex) if (v >= 0 && v < bakedVerts.Count) dots.Add(m.MultiplyPoint3x4(bakedVerts[v]));
            }
            dotsUntil = Time.realtimeSinceStartup + 2f * DrapePanel.RefreshSeconds;   // kept alive by the panel's reads: a hidden panel draws none
        }

        static int Nearest(float[] rest, Vec3 at)
        {
            if (rest == null) return -1;
            int best = -1;
            double bd = double.PositiveInfinity;
            for (int i = 0; i + 2 < rest.Length; i += 3)
            {
                double dx = rest[i] - at.X, dy = rest[i + 1] - at.Y, dz = rest[i + 2] - at.Z, d = dx * dx + dy * dy + dz * dz;
                if (d < bd) { bd = d; best = i / 3; }
            }
            return best;
        }

        bool SectionOpen()
        {
            if (base.panel == null) return false;
            for (VisualElement x = this; x != null; x = x.hierarchy.parent)
                if (x.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        void DrawDots(IToolDraw d)
        {
            DrawnDots = 0;
            if (dots.Count == 0 || Time.realtimeSinceStartup >= dotsUntil) return;
            var cam = ctx.Viewport != null ? ctx.Viewport.ViewCamera : null;
            if (!cam) return;
            var eye = cam.transform.position;
            foreach (var p in dots)
            {
                DrapeOverlay.Cross(d, p, eye, DrapeOverlay.ParticleArm * 1.5f, DrapeOverlay.HoleDot);
                DrawnDots++;
            }
        }
    }
}
