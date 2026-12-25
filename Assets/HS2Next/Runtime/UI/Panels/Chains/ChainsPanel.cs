// The hair physics panel (panel id "chains"): the selected character, the primary one when several are selected, which then edit nothing of
// it. With an item or a folder selected the panel stays on the last character. From the top: «Parts that swing» (a row per part with chains: its name chooses the part
// the sections below act on, the two-way switch «Game» / «New physics», the status line); «This part» (the chosen part's live values as sliders and switches, «Compare
// with the game's swing», «Reset values», the part's findings as sentences); «Paint» (the paint tool's two modes, the brush, its size and «Set»'s value); «Wind» (the
// scene's wind, the same rows as the Scene panel's). Everything edits through StudioOps, so the panel works with the bridge off. Subscribed from attach to detach: a
// closed panel reads nothing; its state is read four times a second only while it is shown; the tool's overlay comes from the tool alone.
// Element names (ui.query / ui.input): chains-panel, chains-none, chains-primary, chains-node, chains-parts, chains-part-<p> (-name, -switch, -game, -new, -status),
// chains-this, chains-this-name, chains-value-<value>, chains-compare, chains-compare-on, chains-reset, chains-findings, chains-finding-<id>, chains-paint, chains-mode
// (chains-mode-paintShape, chains-mode-paintAngle), chains-brush (chains-brush-harder, -softer, -set, -erase), chains-brush-radius, chains-brush-value, chains-paint-hint,
// chains-wind (ChainsWindView), section-<title key>; <p> = the part key's tag (ChainsCalls.Tag).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HS2Next.Api.Unity;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Core;
using HS2Next.UI.Widgets;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public sealed class ChainsPanel : VisualElement
    {
        /// <summary>How often the state is read while the panel is shown.</summary>
        public const float RefreshSeconds = 0.25f;
        /// <summary>m/s per unit/s, cm per unit (the shown units of maxSpeed and of the brush).</summary>
        const double SpeedScale = ChainsWindView.SpeedScale, SizeScale = ChainsWindView.SizeScale;

        /// <summary>The panel on the shell now, or null.</summary>
        public static ChainsPanel Current { get; private set; }

        // the sections stay open or closed across rebuilds of the panel; the chosen part of each character and the paint mode the brush's labels follow last while
        // the app runs
        static readonly Dictionary<string, bool> opened = new Dictionary<string, bool>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> chosen = new Dictionary<string, string>(StringComparer.Ordinal);
        static string paintMode = ChainsCalls.ModeShape;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            opened.Clear();
            chosen.Clear();
            paintMode = ChainsCalls.ModeShape;
        }

        readonly UiContext ctx;
        readonly Label none, primary, nodeName, thisName, compareOn, hint;
        readonly VisualElement body, partsList, findings;
        readonly Toggle compare;
        readonly Button resetButton;
        readonly SegmentedButtons modes, brushes;
        readonly NumberSlider radius, value;
        readonly ChainsWindView wind;
        readonly List<VisualElement> characterOnly = new List<VisualElement>();
        readonly List<ChainsNumberRow> numbers = new List<ChainsNumberRow>();
        readonly List<ChainsSwitchRow> switches = new List<ChainsSwitchRow>();
        readonly List<ChainsPartRow> parts = new List<ChainsPartRow>();
        readonly List<(ChainsPartRow row, Button name, SegmentedButtons sw, Label status)> partRows = new List<(ChainsPartRow, Button, SegmentedButtons, Label)>();
        ChainTool tool;
        string listed, findingsListed, lastCharacter;
        float nextRead;
        int toolVersion = -1;
        bool dirty = true, hidden;

        /// <summary>Reads of the state so far (tests: none while the panel is closed).</summary>
        public int Reads { get; private set; }
        /// <summary>The character shown, or null; the part the sections act on, or null.</summary>
        public string Node { get; private set; }
        public string Part { get; private set; }
        /// <summary>The parts listed (tests).</summary>
        public IReadOnlyList<ChainsPartRow> Parts => parts;
        /// <summary>The tool the panel began, while it runs.</summary>
        public ChainTool Tool => tool;
        /// <summary>The value rows and the switch rows (tests).</summary>
        public IReadOnlyList<ChainsNumberRow> Numbers => numbers;
        public IReadOnlyList<ChainsSwitchRow> Switches => switches;
        public ChainsWindView Wind => wind;

        public ChainsPanel(UiContext ctx)
        {
            this.ctx = ctx;
            name = "chains-panel";
            AddToClassList("hs-drape");
            style.flexGrow = 1;
            focusable = true;
            DrapeUiModule.Style(this);
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
            PanelKit.EveryFrame(this, Tick, fromConstruction: false);

            none = InspectorUi.Note("drape.selectCharacter");
            none.name = "chains-none";
            Add(none);
            primary = InspectorUi.Note("drape.primaryOnly");
            primary.name = "chains-primary";
            Add(primary);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "chains-scroll" };
            scroll.AddToClassList("hs-drape__scroll");
            Add(scroll);
            body = new VisualElement { name = "chains-content" };
            scroll.Add(body);
            nodeName = Text(body, "chains-node", "hs-drape__name");

            // the parts
            var ps = Section("chains.section.parts", true, "chains-parts");
            partsList = new VisualElement { name = "chains-parts-list" };
            ps.Add(partsList);

            // this part
            var ts = Section("chains.section.part", true, "chains-this");
            thisName = Text(ts, "chains-this-name", "hs-drape__name");
            Number(ts, ClothValues.Shape, "chains.value.shape", 0, ClothValues.MaxShape, ClothValues.DefaultShape, 1, "0.00", v => v.Shape);
            Number(ts, ClothValues.Angle, "chains.value.angle", 0, ClothValues.MaxAngle, ClothValues.DefaultAngle, 1, "0.00", v => v.Angle);
            Number(ts, ClothValues.Damping, "chains.value.damping", 0, ClothValues.MaxChainDamping, ClothValues.DefaultChainDamping, 1, "0.00", v => v.Damping);
            Number(ts, ClothValues.Inertia, "chains.value.inertia", 0, ClothValues.MaxInertia, ClothValues.DefaultInertia, 1, "0.00", v => v.Inertia);
            Number(ts, ClothValues.Gravity, "chains.value.gravity", 0, ClothValues.MaxGravity, ClothValues.DefaultGravity, 1, "0.00", v => v.Gravity);
            Number(ts, ClothValues.Sag, "chains.value.sag", 0, ClothValues.MaxSag, ClothValues.DefaultSag, 1, "0.00", v => v.Sag);
            Number(ts, ClothValues.Radius, "chains.value.radius", 0, ClothValues.MaxRadius, ClothValues.DefaultRadius, 1, "0.00", v => v.Radius);
            Number(ts, ClothValues.Lateral, "chains.value.lateral", 0, ClothValues.MaxLateral, ClothValues.DefaultLateral, 1, "0.00", v => v.Lateral);
            Number(ts, ClothValues.LateralBand, "chains.value.lateralBand", 0, ClothValues.MaxLateralBand, ClothValues.DefaultLateralBand, 1, "0.00", v => v.LateralBand);
            Number(ts, ClothValues.LateralReach, "chains.value.lateralReach", ClothValues.MinLateralReach, ClothValues.MaxLateralReach, ClothValues.DefaultLateralReach, 1, "0.0",
                v => v.LateralReach);
            Number(ts, ClothValues.WindResponse, "chains.value.windResponse", 0, ClothValues.MaxWindResponse, ClothValues.DefaultWindResponse, 1, "0", v => v.WindResponse);
            Number(ts, ClothValues.MaxSpeed, "chains.value.maxSpeed", 0, ClothValues.MaxChainSpeed, ClothValues.DefaultMaxSpeed, SpeedScale, "0.#", v => v.MaxSpeed);
            Switch(ts, ClothValues.CollideBody, "chains.value.collideBody", v => v.CollideBody);
            Switch(ts, ClothValues.CollideClothes, "chains.value.collideClothes", v => v.CollideClothes);
            var cmpBar = Bar("chains-compare-bar");
            compare = new Toggle { name = "chains-compare" };
            Loc.Bind(compare, "chains.compare", (e, s) => ((Toggle)e).label = s);
            compare.RegisterValueChangedCallback(e => { if (e.target == compare) Compare(e.newValue); });
            cmpBar.Add(compare);
            compareOn = Loc.Label("chains.compare.on");
            compareOn.name = "chains-compare-on";
            compareOn.AddToClassList("hs-drape__note");
            cmpBar.Add(compareOn);
            ts.Add(cmpBar);
            var rBar = Bar("chains-reset-bar");
            resetButton = Loc.Button("chains.reset", ResetValues);
            resetButton.name = "chains-reset";
            rBar.Add(resetButton);
            ts.Add(rBar);
            findings = new VisualElement { name = "chains-findings" };
            ts.Add(findings);

            // the paint
            var pt = Section("chains.section.paint", true, "chains-paint");
            modes = Choice(pt, "chains-mode", ChainsCalls.Modes.Select(m => "chains.mode." + m).ToArray(), ChainsCalls.Modes.Select(m => "chains-mode-" + m).ToArray(), ModeChosen);
            brushes = new SegmentedButtons(ChainsCalls.Brushes.Select(_ => "").ToArray()) { name = "chains-brush" };
            for (int i = 0; i < ChainsCalls.Brushes.Length; i++) brushes.Buttons[i].name = "chains-brush-" + ChainsCalls.Brushes[i];
            brushes.Selected += i => { ChainsToolValues.SetBrush(ChainsCalls.Brushes[i]); ShowTool(); };
            pt.Add(brushes);
            radius = new NumberSlider(L10n.Get("chains.brush.radius"), ChainsCalls.RadiusMin * SizeScale, ChainsCalls.RadiusMax * SizeScale)
                { name = "chains-brush-radius", TypedMin = ChainsCalls.RadiusMin * SizeScale, TypedMax = ChainsCalls.RadiusMax * SizeScale, Format = "0.0" };
            Loc.Bind(radius.LabelElement, "chains.brush.radius");
            radius.DefaultValue = () => ChainsCalls.Radius * SizeScale;
            radius.Edited += (p, v) => ChainsToolValues.SetRadius((float)(v / SizeScale));
            pt.Add(radius);
            value = new NumberSlider(L10n.Get("chains.brush.value"), 0, ClothPaintedChain.MaxShape) { name = "chains-brush-value", TypedMin = 0, TypedMax = ClothPaintedChain.MaxShape, Format = "0" };
            Loc.Bind(value.LabelElement, "chains.brush.value");
            value.DefaultValue = () => paintMode == ChainsCalls.ModeAngle ? ChainsCalls.SetAngle : ChainsCalls.SetShape;
            value.Edited += (p, v) => ChainsToolValues.SetValue(ChainsCalls.ChannelOf(paintMode), (float)v);
            pt.Add(value);
            hint = Text(pt, "chains-paint-hint", "hs-drape__status");

            // the wind (the scene's, not the character's: shown with no character too)
            var ws = Section("chains.section.wind", false, "chains-wind-section", false);
            wind = new ChainsWindView(ctx, "chains-wind");
            ws.Add(wind);
        }

        // ------------------------------------------------------------ pieces

        static Label Text(VisualElement parent, string id, string cls)
        {
            var l = new Label { name = id };
            l.AddToClassList(cls);
            parent.Add(l);
            return l;
        }

        static VisualElement Bar(string id)
        {
            var b = new VisualElement { name = id };
            b.AddToClassList("hs-drape__bar");
            return b;
        }

        static SegmentedButtons Choice(VisualElement parent, string id, IReadOnlyList<string> keys, IReadOnlyList<string> names, Action<int> picked)
        {
            var s = new SegmentedButtons(keys.Select(_ => "").ToArray()) { name = id };
            for (int i = 0; i < keys.Count; i++)
            {
                var b = s.Buttons[i];
                b.name = names[i];
                Loc.Bind(b, keys[i], (e, t) => { ((Button)e).text = t; e.tooltip = t; });
            }
            s.Selected += picked;
            parent.Add(s);
            return s;
        }

        // a section: its fold (section-<title key>) holds one element named by its id, which the section's rows go into
        VisualElement Section(string titleKey, bool open, string id, bool ofCharacter = true)
        {
            bool shown = opened.TryGetValue(titleKey, out bool o) ? o : open;
            var fold = InspectorUi.Section(titleKey, shown, "section-" + titleKey);
            fold.RegisterValueChangedCallback(e => { if (e.target == fold) opened[titleKey] = e.newValue; });
            var inner = new VisualElement { name = id };
            fold.Add(inner);
            body.Add(fold);
            if (ofCharacter) characterOnly.Add(fold);
            return inner;
        }

        readonly List<Func<ClothChainValues, float>> numberGets = new List<Func<ClothChainValues, float>>();
        readonly List<Func<ClothChainValues, bool>> switchGets = new List<Func<ClothChainValues, bool>>();

        void Number(VisualElement parent, string v, string labelKey, double min, double max, double def, double scale, string format, Func<ClothChainValues, float> get)
        {
            var r = new ChainsNumberRow(ctx, "chains-value-" + v, v, labelKey, min, max, def, scale, format, OpLabels.HairPhysics, WriteValue, MarkDirty);
            numbers.Add(r);
            numberGets.Add(get);
            parent.Add(r);
        }

        void Switch(VisualElement parent, string v, string labelKey, Func<ClothChainValues, bool> get)
        {
            var r = new ChainsSwitchRow(ctx, "chains-value-" + v, v, labelKey, WriteValue, MarkDirty);
            switches.Add(r);
            switchGets.Add(get);
            parent.Add(r);
        }

        OpResult WriteValue(string name, JToken v, string mergeKey) => Node == null || Part == null ? null : ChainsCalls.Set(ctx, Node, Part, name, v, mergeKey);

        /// <summary>The panel reads the blocks again in its next frame.</summary>
        public void MarkDirty() => dirty = true;

        /// <summary>Chooses the part the sections act on (the State tab's «Open in panel»).</summary>
        public void Choose(string node, string part)
        {
            if (node != null && part != null) chosen[node] = ClothPartKeys.Canonical(part) ?? part;
            MarkDirty();
        }

        // ------------------------------------------------------------ operations

        void Compare(bool game)
        {
            if (Node == null || Part == null) return;
            ctx.ShowResult(ChainsCalls.Compare(ctx, Node, Part, game));
            MarkDirty();
        }

        void ResetValues()
        {
            if (Node == null || Part == null) return;
            ctx.ShowResult(ChainsCalls.Reset(ctx, Node, Part));
            MarkDirty();
        }

        // ------------------------------------------------------------ the tool

        // a mode button: begins the tool in that mode, or ends it when it runs in that mode
        void ModeChosen(int i)
        {
            string mode = ChainsCalls.Modes[i];
            paintMode = mode;
            if (tool != null && tool.Mode == mode)
            {
                ctx.Tools.End(tool);
                ShowTool();
                return;
            }
            BeginTool(mode);
        }

        /// <summary>Begins the tool in <paramref name="mode"/> (tests and the mode buttons). False when the view refused it.</summary>
        public bool BeginTool(string mode)
        {
            paintMode = Array.IndexOf(ChainsCalls.Modes, mode) >= 0 ? mode : ChainsCalls.ModeShape;
            var t = new ChainTool(ctx, paintMode, () => Node, () => Part, ToolEnded);
            bool ok = ctx.Tools.Begin(t, new ToolOptions { PassThrough = true, Filter = new ToolPickFilter { CharactersOnly = true }, Hint = ChainTool.HintKey });
            if (ok) tool = t;
            else if (ctx.Tools.Refusal != null) ctx.Toasts?.Show(ctx.L10n.Get(ctx.Tools.Refusal), ToastKind.Warning);
            ShowTool();
            return ok;
        }

        /// <summary>Ends the tool when it runs (tests).</summary>
        public void EndTool()
        {
            if (tool != null) ctx.Tools.End(tool);
            ShowTool();
        }

        void ToolEnded(ChainTool t)
        {
            if (tool != t) return;
            tool = null;
            ShowTool();
        }

        void ShowTool()
        {
            toolVersion = ChainsToolValues.Version;
            modes.SetDisplay(tool != null ? Array.IndexOf(ChainsCalls.Modes, tool.Mode) : -1, false);
            bool angle = paintMode == ChainsCalls.ModeAngle;
            string[] keys = { angle ? "chains.brush.narrower" : "chains.brush.stiffer", angle ? "chains.brush.wider" : "chains.brush.softer", "chains.brush.set", "chains.brush.erase" };
            for (int i = 0; i < keys.Length; i++)
            {
                string t = ctx.L10n.Get(keys[i]);
                var b = brushes.Buttons[i];
                if (b.text != t) { b.text = t; b.tooltip = t; }
            }
            brushes.SetDisplay(Array.IndexOf(ChainsCalls.Brushes, ChainsToolValues.Brush), false);
            if (!radius.Dragging) radius.SetDisplay(ChainsToolValues.Radius * SizeScale, false);
            double vmax = angle ? ClothPaintedChain.MaxAngle : ClothPaintedChain.MaxShape;
            if (value.Max != vmax)
            {
                value.Max = value.TypedMax = vmax;
                if (value.Slider != null) value.Slider.highValue = (float)vmax;
            }
            if (!value.Dragging) value.SetDisplay(ChainsToolValues.ValueOf(ChainsCalls.ChannelOf(paintMode)), false);
            var vd = ChainsToolValues.Brush == ChainsCalls.BrushSet ? DisplayStyle.Flex : DisplayStyle.None;
            if (value.style.display != vd) value.style.display = vd;
            string h = tool != null ? ctx.L10n.Get(ChainTool.HintKey) : "";
            if (hint.text != h) hint.text = h;
            var hd = tool != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (hint.style.display != hd) hint.style.display = hd;
        }

        // ------------------------------------------------------------ life

        void OnAttached(AttachToPanelEvent e)
        {
            Current = this;
            ctx.SceneChanged -= OnSceneChanged;
            ctx.SceneChanged += OnSceneChanged;
            ctx.SceneCleared -= MarkDirty;
            ctx.SceneCleared += MarkDirty;
            ctx.SceneLoaded -= OnLoaded;
            ctx.SceneLoaded += OnLoaded;
            ctx.SelectionChanged -= OnSelection;
            ctx.SelectionChanged += OnSelection;
            dirty = true;
        }

        void OnDetached(DetachFromPanelEvent e)
        {
            if (Current == this) Current = null;
            ctx.SceneChanged -= OnSceneChanged;
            ctx.SceneCleared -= MarkDirty;
            ctx.SceneLoaded -= OnLoaded;
            ctx.SelectionChanged -= OnSelection;
            // a layout rebuild detaches and re-attaches the panel at once: the tool keeps running (as with the panel hidden)
            bool relayout = ctx.Shell != null && ctx.Shell.Rebuilding;
            if (tool != null && !relayout) ctx.Tools.End(tool);
        }

        void OnLoaded(SceneLoadedArgs a) => dirty = true;
        void OnSelection(SelectionChangedArgs a) => dirty = true;
        void OnSceneChanged(SceneChangeBatch b) => dirty = true;

        bool ShownNow()
        {
            if (panel == null) return false;
            for (VisualElement x = this; x != null; x = x.hierarchy.parent)
                if (x.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        void Tick()
        {
            float now = Time.unscaledTime;
            bool due = now >= nextRead;
            if (!due && (hidden || !dirty) && toolVersion == ChainsToolValues.Version) return;
            if (due) nextRead = now + RefreshSeconds;
            hidden = !ShownNow();
            if (hidden || (ctx.ActiveEdit != null && ctx.ActiveEdit.IsOpen)) return;
            Reads++;
            dirty = false;
            Read();
        }

        // ------------------------------------------------------------ reading

        string PanelCharacter()
        {
            string id = ctx.Selection.Primary;
            var n = id != null ? ctx.Model.Find(id) : null;
            if (n != null && n.Kind == NodeKind.Chara) return id;
            return lastCharacter != null && ctx.Model.Find(lastCharacter)?.Kind == NodeKind.Chara ? lastCharacter : null;
        }

        /// <summary>Reads the panel's character, its parts, the chosen part's values and findings, the tool's values (tests call it to read at once).</summary>
        public void Read()
        {
            string was = Node;
            Node = PanelCharacter();
            if (Node != null) lastCharacter = Node;
            if (Node != was) listed = findingsListed = null;
            bool has = Node != null, alone = has && ctx.Selection.Count <= 1;
            none.style.display = has ? DisplayStyle.None : DisplayStyle.Flex;
            primary.style.display = has && ctx.Selection.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            nodeName.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            string label = has ? ctx.Model.Find(Node)?.Label ?? "" : "";
            if (nodeName.text != label) nodeName.text = label;
            foreach (var x in characterOnly)
            {
                x.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
                x.SetEnabled(alone);
            }
            ShowTool();
            wind.Read();
            parts.Clear();
            if (has) parts.AddRange(ChainsCalls.Parts(ctx, Node));
            // the chosen part: the one asked for, else the first with new physics, else the first
            string want = has && chosen.TryGetValue(Node, out var c) ? c : null;
            if (want == null || !parts.Any(p => p.Part == want)) want = (parts.FirstOrDefault(p => p.On) ?? parts.FirstOrDefault())?.Part;
            Part = want;
            if (Node != null && Part != null) chosen[Node] = Part;
            ReadParts();
            ReadPart();
        }

        void ReadParts()
        {
            var sb = new StringBuilder();
            foreach (var r in parts) sb.Append(r.Part).Append('/').Append(r.Ref).Append('/').Append(r.On ? 1 : 0).Append(r.Missing ? 1 : 0).Append(';');
            string now = sb.ToString();
            if (now != listed)
            {
                listed = now;
                partsList.Clear();
                partRows.Clear();
                foreach (var r in parts) partsList.Add(PartRow(r));
            }
            foreach (var (row, nm, sw, status) in partRows)
            {
                nm.EnableInClassList(InspectorUi.RowSelected, row.Part == Part);
                sw.SetDisplay(row.On ? 1 : 0, false);
                string t = ChainsCalls.StatusText(ctx, row, row.On ? ChainsCalls.Instance(ctx, Node, row.Part) : null);
                if (status.text != (t ?? "")) status.text = t ?? "";
                var d = t != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (status.style.display != d) status.style.display = d;
            }
        }

        VisualElement PartRow(ChainsPartRow r)
        {
            string id = "chains-part-" + ChainsCalls.Tag(r.Part);
            var box = new VisualElement { name = id };
            var line = Bar(id + "-line");
            string part = r.Part;
            var nm = new Button(() => Choose(Node, part)) { name = id + "-name", text = ChainsCalls.PartName(ctx, r.Part), tooltip = ChainsCalls.PartTip(r) };
            nm.AddToClassList("hs-drape__garment");
            if (r.Chains == 0) nm.AddToClassList(InspectorUi.Dim);
            line.Add(nm);
            var sw = ChainsSection.Switch(ctx, id, r, () => Node, MarkDirty);
            line.Add(sw);
            box.Add(line);
            var status = new Label { name = id + "-status" };
            status.AddToClassList("hs-drape__status");
            box.Add(status);
            partRows.Add((r, nm, sw, status));
            return box;
        }

        // the chosen part's values as they act, its comparison and its findings
        void ReadPart()
        {
            var row = parts.FirstOrDefault(p => p.Part == Part);
            string pn = row != null ? ChainsCalls.PartName(ctx, row.Part) : "";
            if (thisName.text != pn) thisName.text = pn;
            var ch = row != null && row.On ? ChainsCalls.Instance(ctx, Node, row.Part) : null;
            var block = ChainsCalls.Block(ctx, Node);
            var entry = row != null && row.On ? block?.FindChain(row.Part, row.Ref) : null;
            var v = ClothValues.Chain(entry?.Values);
            bool live = entry != null;
            for (int i = 0; i < numbers.Count; i++)
            {
                numbers[i].Show(numberGets[i](v));
                numbers[i].SetEnabled(live);
            }
            for (int i = 0; i < switches.Count; i++)
            {
                switches[i].Show(switchGets[i](v));
                switches[i].SetEnabled(live);
            }
            bool game = ch != null && ch.ShowGame;
            compare.SetValueWithoutNotify(game);
            compare.SetEnabled(ch != null);
            var cd = game ? DisplayStyle.Flex : DisplayStyle.None;
            if (compareOn.style.display != cd) compareOn.style.display = cd;
            resetButton.SetEnabled(live && entry.Values != null && !entry.Values.IsEmpty);
            var fs = row != null ? ChainsCalls.Findings(ctx, row, ch) : new List<(string id, string text)>();
            var sb = new StringBuilder();
            foreach (var (id, text) in fs) sb.Append(id).Append('=').Append(text).Append('\n');
            string now = sb.ToString();
            if (now == findingsListed) return;
            findingsListed = now;
            findings.Clear();
            foreach (var (id, text) in fs)
            {
                var l = new Label(text) { name = "chains-finding-" + ChainsCalls.FindingTag(id) };
                l.AddToClassList("hs-drape__status");
                findings.Add(l);
            }
        }
    }
}
