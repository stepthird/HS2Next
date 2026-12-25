// The Drape panel (panel id "drape"): the selected character, the primary one when several are selected, which then edit nothing of it. With an item or a folder selected the
// panel stays on the last character. From the top: the worn garments and the body field; the tool (fourteen modes, size, strength, front only); (7.3) undressing,
// tearing and grabbing (DrapeUndressSection: «Damage» and «Quick tear», the openings, take off, loosen, tears, the grabs); (7.3a) the tear look of the chosen
// garment (DrapeLookSection: its weak points, small holes, look values, presets); the settle; the garment's switches; its fabric values; the layers; the
// body masks; the weights; the store of definitions. The garment the sections act on is the row chosen in the list. Everything
// edits through StudioOps, so the panel works with the bridge off. Subscribed from attach to detach: a closed panel reads nothing; its state is read four times a second only
// while it is shown; the tool's overlays come from the tool alone. The field line (7.2 trial 2): while the character moves (something of its pose moved beyond the
// pose tolerance in the last 0.5 s, ClothPart.Plays) it asks to stop the motion, naming the pause key when the keymap binds one, and offers no «Bake»; standing still
// it shows the field (ready within the tolerance, baking with «Cancel», not baked with «Bake»), and a character still for 0.5 s with no field for its pose gets one bake
// by itself (once per still pose; not after a cancel). The line's text and each button's display change only when they differ (FieldChanges counts them).
// Element names (ui.query / ui.input): drape-none, drape-primary, drape-node, drape-garments,
// drape-garment-<i>, drape-garment-<i>-shared (7.4: the pieces a still drape stops), drape-make, drape-takeback, drape-reset, drape-field, drape-bake, drape-cancel, drape-voxel (drape-voxel-normal, drape-voxel-fine), drape-setup-flaps,
// drape-setup-avoid, drape-mode (drape-mode-<mode>), drape-size, drape-strength, drape-front, drape-freeze-all, drape-thaw-all, drape-mend-all, drape-hint, drape-status,
// drape-resettle, drape-letfall, drape-letfall-hint, drape-resettle-auto, drape-last, drape-flaps, drape-flaps-remove, drape-flaps-restore, drape-field-<value>,
// drape-layer-<i> (-up, -down), drape-mask-<upper|lower|bra> (-game, -off, -coverage), drape-mask-note, drape-weights-source (drape-weights-<source>), drape-weights-repaint,
// drape-weights-last, drape-def-name, drape-def-save, drape-def-<i> (-apply, -delete), section-<title key>; the sections «Undress, tear, grab» and «Tear look»
// name their own (DrapeUndressSection, DrapeLookSection; the latter sits in drape-look).
using System;
using System.Collections.Generic;
using System.Globalization;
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
    public sealed class DrapePanel : VisualElement
    {
        /// <summary>How often the state is read while the panel is shown.</summary>
        public const float RefreshSeconds = 0.25f;

        /// <summary>The panel on the shell now, or null.</summary>
        public static DrapePanel Current { get; private set; }

        // the sections stay open or closed across rebuilds of the panel; the setup switches of «Make cloth» and the weights' source last while the app runs
        static readonly Dictionary<string, bool> opened = new Dictionary<string, bool>(StringComparer.Ordinal);
        static bool removeFlaps = true, avoidOthers = true;
        /// <summary>The setup switches of «Make cloth» («Remove inner flaps», «Avoid other garments»; on by default), which the section «Cloth» uses too.</summary>
        public static bool RemoveFlaps => removeFlaps;
        public static bool AvoidOthers => avoidOthers;
        static string weightSource;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            opened.Clear();
            removeFlaps = avoidOthers = true;
            weightSource = null;
            AutoBake = true;
        }

        static readonly string[] voxelKeys = { "drape.voxel.normal", "drape.voxel.fine" };
        static readonly string[] voxelNames = { "drape-voxel-normal", "drape-voxel-fine" };
        static readonly string[] maskStates = { ClothMaskSet.Game, ClothMaskSet.Off, ClothMaskSet.Coverage };

        readonly UiContext ctx;
        readonly Label none, primary, nodeName, fieldLine, hint, status, lastSettle, lastWeights, maskNote, flapsCount;
        readonly VisualElement body, garmentsList, layersList, defList;
        readonly Button makeButton, takeBackButton, resetButton, bakeButton, cancelButton, freezeAll, thawAll, mendAll, flapsRemove, flapsRestore;
        readonly SegmentedButtons voxel, modes, sources;
        readonly SegmentedButtons[] masks = new SegmentedButtons[3];
        readonly Toggle setupFlaps, setupAvoid, front, resettleAuto, flapsToggle;
        readonly NumberSlider size, strength;
        readonly TextField defName;
        readonly List<VisualElement> characterOnly = new List<VisualElement>();
        readonly List<DrapeRow> rows = new List<DrapeRow>();
        readonly List<DrapeGarmentRow> garments = new List<DrapeGarmentRow>();
        DrapeTool tool;
        readonly DrapeUndressSection undress;
        readonly DrapeLookSection look;
        ClothPart subscribed;
        string listed, layersListed, defsListed, lastCharacter;
        // the field bar's buttons as last shown
        bool? bakeShown, cancelShown;
        float nextRead;
        int valuesVersion = -1;
        bool dirty = true, hidden;
        // the definitions of the character's garments, by their resource names (content-addressed: a name always holds the same definition): those the last
        // read of the values used (defsBefore) and those this read used (defs); none is kept across a change of the scene's store
        Dictionary<string, ClothDefinition> defs = new Dictionary<string, ClothDefinition>(StringComparer.Ordinal);
        Dictionary<string, ClothDefinition> defsBefore = new Dictionary<string, ClothDefinition>(StringComparer.Ordinal);
        ResStore defsRes;

        /// <summary>Reads of the state so far (tests: none while the panel is closed).</summary>
        public int Reads { get; private set; }
        /// <summary>Changes of the field line's text and of the display of «Bake» and «Cancel» (7.2 trial 2: none while the field's state holds).</summary>
        public int FieldChanges { get; private set; }
        /// <summary>Bakes the panel asked by itself for a still character without a field for its pose.</summary>
        public int AutoBakes { get; private set; }
        /// <summary>The panel (while shown) and a drape tool (while it runs) ask a bake by themselves for a character still for 0.5 s with no field for its pose
        /// (ClothPart.AutoBakeDue; on; tests that need a pose without a field turn it off).</summary>
        public static bool AutoBake = true;
        /// <summary>The character shown, or null.</summary>
        public string Node { get; private set; }
        /// <summary>The garment the sections act on (the row chosen in the list), or null.</summary>
        public ClothGarmentKey? Garment { get; private set; }
        /// <summary>The garments listed (tests).</summary>
        public IReadOnlyList<DrapeGarmentRow> Garments => garments;
        /// <summary>The value rows (tests).</summary>
        public IReadOnlyList<DrapeRow> Rows => rows;
        /// <summary>The tool the panel began, while it runs.</summary>
        public DrapeTool Tool => tool;
        /// <summary>The last «Make cloth» of the panel (its flap removals end when the field is ready), or null.</summary>
        public DrapeMakeResult LastMake { get; private set; }
        /// <summary>The mode the panel shows (one of DrapeTool.Modes).</summary>
        public string Mode => tool != null ? tool.Mode : DrapeTool.ModeOff;
        /// <summary>(7.3) The section «Undress, tear, grab».</summary>
        public DrapeUndressSection Undress => undress;
        /// <summary>(7.3a) The section «Tear look».</summary>
        public DrapeLookSection Look => look;
        /// <summary>(7.3) The chosen garment's values as they act (the entry over its definition over the defaults), as last read; null without a cloth entry.</summary>
        public ClothPartValues GarmentValues { get; private set; }

        // the tool's modes whose strength is a drag's (the others take a stroke's)
        static bool DragStrong(string mode) => mode == DrapeTool.ModeDrag || mode == DrapeTool.ModeSlide || mode == DrapeTool.ModeGrab;

        public DrapePanel(UiContext ctx)
        {
            this.ctx = ctx;
            name = "drape-panel";
            AddToClassList("hs-drape");
            style.flexGrow = 1;
            focusable = true;
            DrapeUiModule.Style(this);
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
            PanelKit.EveryFrame(this, Tick, fromConstruction: false);

            none = InspectorUi.Note("drape.selectCharacter");
            none.name = "drape-none";
            Add(none);
            primary = InspectorUi.Note("drape.primaryOnly");
            primary.name = "drape-primary";
            Add(primary);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "drape-scroll" };
            scroll.AddToClassList("hs-drape__scroll");
            Add(scroll);
            body = new VisualElement { name = "drape-content" };
            scroll.Add(body);
            nodeName = Text(body, "drape-node", "hs-drape__name");

            // the garments and the field
            var gs = Section("drape.section.garments", true, "drape-garments");
            garmentsList = new VisualElement { name = "drape-garments-list" };
            gs.Add(garmentsList);
            var bar = Bar("drape-garment-bar");
            makeButton = Btn(bar, "drape-make", "drape.make", MakeCloth);
            takeBackButton = Btn(bar, "drape-takeback", "drape.takeBack", () => OnGarment(k => DrapeCalls.TakeBack(ctx, Node, k)));
            resetButton = Btn(bar, "drape-reset", "drape.reset", () => OnGarment(k => DrapeCalls.Reset(ctx, Node, k)));
            gs.Add(bar);
            var fieldBar = Bar("drape-field-bar");
            fieldLine = new Label { name = "drape-field" };
            fieldLine.AddToClassList("hs-drape__grow");
            fieldBar.Add(fieldLine);
            bakeButton = Btn(fieldBar, "drape-bake", "drape.bake", () => Apply(DrapeCalls.Bake(ctx, Node)));
            cancelButton = Btn(fieldBar, "drape-cancel", "drape.field.cancel", () => Apply(DrapeCalls.Cancel(ctx, Node, DrapeCalls.CancelField)));
            gs.Add(fieldBar);
            voxel = Choice(gs, "drape-voxel", voxelKeys, voxelNames, i => Apply(DrapeCalls.SetScene(ctx, ClothValues.Voxel, new JValue(i == 1 ? ClothValues.VoxelFine : SceneClothWorld.DefaultVoxel))));
            var setup = Bar("drape-setup");
            setupFlaps = Switch(setup, "drape-setup-flaps", "drape.setup.flaps", on => removeFlaps = on);
            setupAvoid = Switch(setup, "drape-setup-avoid", "drape.avoidOthers", on => avoidOthers = on);
            gs.Add(setup);

            // the tool
            var ts = Section("drape.section.tools", true, "drape-tools", false);   // the tool works on any character in the view: no selection needed
            var names = new string[DrapeTool.Modes.Length];
            for (int i = 0; i < names.Length; i++) names[i] = "drape-mode-" + DrapeTool.Modes[i];
            var keys = DrapeTool.Modes.Select(m => "drape.mode." + m).ToArray();
            modes = Choice(ts, "drape-mode", keys, names, ModeChosen);
            size = new NumberSlider(L10n.Get("drape.size"), DrapeCalls.RadiusMin * 10, DrapeCalls.RadiusMax * 10)
                { name = "drape-size", TypedMin = DrapeCalls.RadiusMin * 10, TypedMax = DrapeCalls.RadiusMax * 10, Format = "0.0" };
            Loc.Bind(size.LabelElement, "drape.size");
            size.DefaultValue = () => DrapeCalls.Radius * 10;
            size.Edited += (p, v) => DrapeToolValues.SetRadius((float)(v / 10));
            ts.Add(size);
            strength = new NumberSlider(L10n.Get("drape.strength"), 0, 1) { name = "drape-strength", TypedMin = 0, TypedMax = 1, Format = "0.00" };
            Loc.Bind(strength.LabelElement, "drape.strength");
            strength.DefaultValue = () => DragStrong(Mode) ? DrapeCalls.DragStrength : DrapeCalls.StrokeStrength;
            strength.Edited += (p, v) => { if (DragStrong(Mode)) DrapeToolValues.SetDragStrength((float)v); else DrapeToolValues.SetStrokeStrength((float)v); };
            ts.Add(strength);
            var toolBar = Bar("drape-tool-bar");
            front = Switch(toolBar, "drape-front", "drape.frontOnly", DrapeToolValues.SetFrontOnly);
            freezeAll = Btn(toolBar, "drape-freeze-all", "drape.freezeAll", () => OnGarment(k => DrapeCalls.FreezeAll(ctx, Node, k, true)));
            thawAll = Btn(toolBar, "drape-thaw-all", "drape.thawAll", () => OnGarment(k => DrapeCalls.FreezeAll(ctx, Node, k, false)));
            mendAll = Btn(toolBar, "drape-mend-all", "drape.mendAll", () => OnGarment(k => DrapeCalls.MendAll(ctx, Node, k)));
            ts.Add(toolBar);
            hint = Text(ts, "drape-hint", "hs-drape__status");
            status = Text(ts, "drape-status", "hs-drape__status");

            // (7.3) undressing, tearing and grabbing: right after the tools, open by default
            var su = Section("drape.section.undress", true, "drape-undress");
            undress = new DrapeUndressSection(ctx, this);
            su.Add(undress);
            rows.AddRange(undress.Rows);

            // (7.3a) the tear look of the chosen garment: right after «Undress, tear, grab», open by default
            var sk = Section("drape.section.look", true, "drape-look");
            look = new DrapeLookSection(ctx, this);
            sk.Add(look);

            // the settle
            var ss = Section("drape.section.settle", false, "drape-settle");
            var settleBar = Bar("drape-settle-bar");
            Btn(settleBar, "drape-resettle", "drape.resettle", () => Apply(DrapeCalls.Resettle(ctx, Node)));
            Btn(settleBar, "drape-letfall", "drape.letFall", () => OnGarment(k => DrapeCalls.LetFall(ctx, Node, k)));
            ss.Add(settleBar);
            var fallHint = Loc.Label("drape.letFall.hint");
            fallHint.name = "drape-letfall-hint";
            fallHint.AddToClassList("hs-drape__status");
            ss.Add(fallHint);
            resettleAuto = Switch(ss, "drape-resettle-auto", "drape.resettleAuto", on => Apply(DrapeCalls.SetScene(ctx, ClothValues.ResettleAuto, new JValue(on))));
            lastSettle = Text(ss, "drape-last", "hs-drape__status");

            // the garment's switches
            var sg = Section("drape.section.garment", false, "drape-garment");
            var flapsBar = Bar("drape-flaps-bar");
            flapsToggle = Switch(flapsBar, "drape-flaps", "drape.flaps", on => Flaps(on ? DrapeCalls.FlapsRemove : DrapeCalls.FlapsRestore));
            flapsCount = new Label { name = "drape-flaps-count" };
            flapsCount.AddToClassList("hs-drape__note");
            flapsBar.Add(flapsCount);
            flapsRemove = Btn(flapsBar, "drape-flaps-remove", "drape.flaps.remove", () => Flaps(DrapeCalls.FlapsRemove));
            flapsRestore = Btn(flapsBar, "drape-flaps-restore", "drape.flaps.restore", () => Flaps(DrapeCalls.FlapsRestore));
            sg.Add(flapsBar);
            On(sg, new DrapeSwitchRow(ctx, this, ClothValues.IslandAttach, "drape.islands", v => v.IslandAttach));
            On(sg, new DrapeSwitchRow(ctx, this, ClothValues.SeamWeld, "drape.weld", v => v.SeamWeld));
            On(sg, new DrapeSwitchRow(ctx, this, ClothValues.AvoidOthers, "drape.avoidOthers", v => v.AvoidOthers));
            On(sg, new DrapeSwitchRow(ctx, this, ClothValues.DoubleSided, "drape.doubleSided", v => v.DoubleSided, null, on => Garment.HasValue ? DrapeCalls.DoubleSided(ctx, Node, Garment.Value, on) : null));
            On(sg, new DrapeSwitchRow(ctx, this, ClothValues.SelfCollision, "drape.selfCollision", v => v.SelfCollision == ClothValues.SelfOn,
                on => new JValue(on ? ClothValues.SelfOn : ClothValues.SelfOff), null, "drape.selfCollision.cost"));

            // the fabric
            var sf = Section("drape.section.fabric", false, "drape-fabric");
            On(sf, new DrapeNumberRow(ctx, this, ClothValues.Shrink, "drape.shrink", v => v.Shrink, 100, null, "0.#"));
            On(sf, new DrapeSwitchRow(ctx, this, ClothValues.ShrinkMovedOnly, "drape.movedOnly", v => v.ShrinkMovedOnly));
            On(sf, new DrapeNumberRow(ctx, this, ClothValues.Compression, "drape.compression", v => v.Compression, 1, null, "0.00"));
            On(sf, new DrapeNumberRow(ctx, this, ClothValues.MaxDistance, "drape.maxDistance", v => v.MaxDistance, 10, 20, "0.#"));
            On(sf, new DrapeNumberRow(ctx, this, ClothValues.BendCompliance, "drape.bend", v => v.BendCompliance, 1, 0.01, "0.#####"));
            On(sf, new DrapeNumberRow(ctx, this, ClothValues.Friction, "drape.friction", v => v.StaticFriction, 1, null, "0.00",
                f => new JArray(f, (float)Math.Round(f * ClothValues.DefaultKineticFriction / ClothValues.DefaultStaticFriction, 4))));
            On(sf, new DrapeNumberRow(ctx, this, ClothValues.Thickness, "drape.thickness", v => v.Thickness, 100, null, "0.0#"));

            // the layers
            var sl = Section("drape.layers", false, "drape-layers");
            layersList = new VisualElement { name = "drape-layers-list" };
            sl.Add(layersList);

            // the body masks
            var sm = Section("drape.masks", false, "drape-masks");
            string[] maskKeys = { "drape.mask.game", "drape.mask.off", "drape.mask.coverage" };
            string[] maskNames = { ClothMaskSet.UpperName, ClothMaskSet.LowerName, ClothMaskSet.BraName };
            for (int m = 0; m < 3; m++)
            {
                string which = maskNames[m];
                var line = Bar("drape-mask-line-" + which);
                var label = Loc.Label("drape.mask." + which);
                label.AddToClassList("hs-drape__label");
                line.Add(label);
                masks[m] = Choice(line, "drape-mask-" + which, maskKeys, maskStates.Select(s => "drape-mask-" + which + "-" + s).ToArray(), i => SetMask(which, maskStates[i]));
                masks[m].AddToClassList("hs-drape__grow");
                sm.Add(line);
            }
            maskNote = Loc.Label("drape.mask.unavailable");
            maskNote.name = "drape-mask-note";
            maskNote.AddToClassList("hs-drape__status");
            sm.Add(maskNote);

            // the weights
            var sw = Section("drape.weights", false, "drape-weights");
            sources = Choice(sw, "drape-weights-source", DrapeCalls.WeightSources.Select(s => "drape.weights." + s).ToArray(),
                DrapeCalls.WeightSources.Select(s => "drape-weights-" + s).ToArray(), i => { weightSource = DrapeCalls.WeightSources[i]; MarkDirty(); });
            var wBar = Bar("drape-weights-bar");
            Btn(wBar, "drape-weights-repaint", "drape.weights.repaint", Repaint);
            sw.Add(wBar);
            lastWeights = Text(sw, "drape-weights-last", "hs-drape__status");

            // the store of definitions
            var sd = Section("drape.section.definition", false, "drape-definition");
            var dBar = Bar("drape-def-bar");
            defName = new TextField { name = "drape-def-name" };
            defName.AddToClassList("hs-drape__grow");
            Loc.Tooltip(defName, "drape.def.name");
            dBar.Add(defName);
            Btn(dBar, "drape-def-save", "drape.def.save", SaveDefinition);
            sd.Add(dBar);
            defList = new VisualElement { name = "drape-def-list" };
            sd.Add(defList);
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

        static SegmentedButtons Choice(VisualElement parent, string id, IReadOnlyList<string> keys, IReadOnlyList<string> names, Action<int> chosen)
        {
            var s = new SegmentedButtons(keys.Select(_ => "").ToArray()) { name = id };
            for (int i = 0; i < keys.Count; i++)
            {
                var b = s.Buttons[i];
                b.name = names[i];
                Loc.Bind(b, keys[i], (e, t) => { ((Button)e).text = t; e.tooltip = t; });
            }
            s.Selected += chosen;
            parent.Add(s);
            return s;
        }

        /// <summary>A row's default button.</summary>
        internal static Button ResetButton(Action click)
        {
            var b = new Button(click) { name = "reset", text = "↺" };
            b.AddToClassList("hs-drape__btn");
            Loc.Tooltip(b, "drape.default");
            return b;
        }

        // a section of the character: its fold (section-<title key>) holds one element named by its id, which the section's rows go into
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

        T On<T>(VisualElement parent, T row) where T : DrapeRow
        {
            parent.Add(row);
            rows.Add(row);
            return row;
        }

        void Apply(OpResult r)
        {
            ctx.ShowResult(r);
            MarkDirty();
        }

        void OnGarment(Func<ClothGarmentKey, OpResult> op)
        {
            if (Node == null || !Garment.HasValue) return;
            Apply(op(Garment.Value));
        }

        /// <summary>The panel reads the blocks again in its next frame.</summary>
        public void MarkDirty() => dirty = true;

        /// <summary>The tooltip of a garment whose mesh cannot be read: the reason, then the sentence that names the renderer, its part and its item.</summary>
        public static string UnreadableTip(UiContext ctx, DrapeGarmentRow r) => r.Why == null ? null : ctx.L10n.Get("drape.unreadable") + "\n" + r.Why;

        /// <summary>A garment row's text: the part, the renderer, the vertices and the state.</summary>
        public static string GarmentText(UiContext ctx, DrapeGarmentRow r) =>
            r.Part + "  " + r.Renderer + "  (" + r.Vertices.ToString("N0", CultureInfo.InvariantCulture) + ")  " + ctx.L10n.Get("drape.state." + r.State);

        // ------------------------------------------------------------ operations

        void MakeCloth()
        {
            if (Node == null || !Garment.HasValue) return;
            var r = DrapeCalls.MakeCloth(ctx, Node, Garment.Value, removeFlaps, avoidOthers);
            Apply(r);
            LastMake = r.Ok ? r.Value as DrapeMakeResult : null;
            if (r.Ok && r.Value is DrapeMakeResult made)
                foreach (var f in made.Flaps) f.WhenDone(x => Apply(x.Result));   // the inner flaps go when the field is ready: their own entry
        }

        void Flaps(string op)
        {
            if (Node == null || !Garment.HasValue) return;
            var r = DrapeCalls.Flaps(ctx, Node, Garment.Value, op);
            Apply(r);
            // (7.3) a torn garment's inner flaps are removed before tearing or after mending: the status line says so
            if (!r.Ok && op == DrapeCalls.FlapsRemove && (DrapeCalls.Part(ctx)?.Instance(Node, Garment.Value)?.TearOperations ?? 0) > 0)
                DrapeUndress.Note(Node, DrapeUndress.StatusFlapsTorn, Garment.Value.Renderer);
            if (r.Ok && r.Value is DrapePending p) p.WhenDone(x => Apply(x.Result));
        }

        void SetMask(string which, string state)
        {
            if (Node == null) return;
            Apply(DrapeCalls.Masks(ctx, Node, which == ClothMaskSet.UpperName ? state : null, which == ClothMaskSet.LowerName ? state : null, which == ClothMaskSet.BraName ? state : null));
        }

        string SourceNow => weightSource ?? (Garment.HasValue ? DrapeCalls.DefaultWeightSource(Garment.Value.Part) : DrapeCalls.WeightSources[0]);

        void Repaint()
        {
            if (Node == null || !Garment.HasValue) return;
            string src = SourceNow;
            var r = DrapeCalls.Weights(ctx, Node, Garment.Value, src);
            Apply(r);
            if (r.Ok && r.Value is DrapeWeights w)
                lastWeights.text = ctx.L10n.Format("drape.weights.last", w.Changed.ToString("N0", CultureInfo.InvariantCulture), ctx.L10n.Get("drape.weights." + (w.Source ?? src)),
                    w.AddedBones, NumberText.Of(w.MeanDistance * 10, "0.0#"));
        }

        void SaveDefinition()
        {
            if (Node == null || !Garment.HasValue) return;
            Apply(DrapeCalls.DefSave(ctx, Node, Garment.Value, string.IsNullOrWhiteSpace(defName.value) ? null : defName.value.Trim()));
            defsListed = null;
        }

        // ------------------------------------------------------------ the tool

        // one of DrapeTool.Modes: «Off» ends the tool; another mode begins it in that mode (a running tool is replaced)
        void ModeChosen(int i)
        {
            string mode = DrapeTool.Modes[i];
            if (mode == DrapeTool.ModeOff)
            {
                if (tool != null) ctx.Tools.End(tool);
                ShowTool();
                return;
            }
            if (tool != null && tool.Mode == mode)
            {
                ShowTool();
                return;
            }
            BeginTool(mode);
        }

        /// <summary>Begins the tool in <paramref name="mode"/> (tests and the mode buttons). False when the view refused it.</summary>
        public bool BeginTool(string mode)
        {
            var t = new DrapeTool(ctx, mode, ToolEnded);
            bool ok = ctx.Tools.Begin(t, new ToolOptions { PassThrough = true, Filter = new ToolPickFilter { CharactersOnly = true }, Hint = t.HintKey });
            if (ok)
            {
                tool = t;
                // the field for the pose now, for the panel's character when it has cloth to drape and stands still
                var cp = DrapeCalls.Part(ctx);
                var f = Node != null && HasStill() ? cp?.DrapeField(Node, true) : null;
                if (f != null && f.State != "ready" && f.State != "baking" && !cp.Plays(Node)) ctx.ShowResult(DrapeCalls.Bake(ctx, Node));
            }
            else if (ctx.Tools.Refusal != null) ctx.Toasts?.Show(ctx.L10n.Get(ctx.Tools.Refusal), ToastKind.Warning);
            ShowTool();
            return ok;
        }

        bool HasStill()
        {
            foreach (var g in garments) if (g.State == DrapeCalls.StateCloth) return true;
            return false;
        }

        void ToolEnded(DrapeTool t)
        {
            if (tool != t) return;
            tool = null;
            ShowTool();
        }

        void ShowTool()
        {
            string mode = Mode;
            modes.SetDisplay(Array.IndexOf(DrapeTool.Modes, mode), false);
            bool on = tool != null;
            string hintText = on ? ctx.L10n.Get(tool.HintKey) : "";
            if (on && mode == DrapeTool.ModeCut) hintText += " " + ctx.L10n.Get(DrapeTool.HintCutSmall);   // (7.3a) a small click draws a small hole
            if (hint.text != hintText) hint.text = hintText;
            var hd = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (hint.style.display != hd) hint.style.display = hd;
            string why = on ? tool.StatusText ?? tool.RefusalText : null;   // (7.3) a press the runtime refused shows its words
            if (status.text != (why ?? "")) status.text = why ?? "";
            var sd = why != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (status.style.display != sd) status.style.display = sd;
            bool frozenMode = mode == DrapeTool.ModeFreeze;
            front.style.display = mode == DrapeTool.ModeFreeze || mode == DrapeTool.ModePin ? DisplayStyle.Flex : DisplayStyle.None;
            freezeAll.style.display = thawAll.style.display = frozenMode ? DisplayStyle.Flex : DisplayStyle.None;
            mendAll.style.display = mode == DrapeTool.ModeButton ? DisplayStyle.Flex : DisplayStyle.None;
            if (!size.Dragging) size.SetDisplay(DrapeToolValues.Radius * 10, false);
            bool drag = DragStrong(mode);
            if (!strength.Dragging) strength.SetDisplay(drag ? DrapeToolValues.DragStrength : DrapeToolValues.StrokeStrength, false);
            front.SetValueWithoutNotify(DrapeToolValues.FrontOnly);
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
            Subscribe(DrapeCalls.Part(ctx));
            dirty = true;
        }

        // (7.3) a session's end: a slide that stuck names where (the status line), and the panel reads again
        void Subscribe(ClothPart p)
        {
            if (subscribed == p) return;
            if (subscribed != null) subscribed.SessionEnded -= OnSessionEnded;
            subscribed = p;
            if (subscribed != null) subscribed.SessionEnded += OnSessionEnded;
        }

        void OnSessionEnded(string node, DrapeSessionResult r)
        {
            DrapeUndress.SessionEnded(ctx, node, r);
            undress.GrabsChanged();
            dirty = true;
        }

        void OnDetached(DetachFromPanelEvent e)
        {
            if (Current == this) Current = null;
            ctx.SceneChanged -= OnSceneChanged;
            ctx.SceneCleared -= MarkDirty;
            ctx.SceneLoaded -= OnLoaded;
            ctx.SelectionChanged -= OnSelection;
            Subscribe(null);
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
            if (!due && (hidden || !dirty)) return;
            if (due) nextRead = now + RefreshSeconds;
            hidden = !ShownNow();
            if (hidden || (ctx.ActiveEdit != null && ctx.ActiveEdit.IsOpen)) return;
            Reads++;
            bool values = dirty || valuesVersion != DrapeToolValues.Version;
            dirty = false;
            if (values) ReadValues();
            ReadState();
        }

        // ------------------------------------------------------------ reading

        string PanelCharacter()
        {
            string id = ctx.Selection.Primary;
            var n = id != null ? ctx.Model.Find(id) : null;
            if (n == null) return lastCharacter != null && ctx.Model.Find(lastCharacter)?.Kind == NodeKind.Chara ? lastCharacter : null;
            if (n.Kind == NodeKind.Chara) return id;
            return lastCharacter != null && ctx.Model.Find(lastCharacter)?.Kind == NodeKind.Chara ? lastCharacter : null;
        }

        void ReadValues()
        {
            valuesVersion = DrapeToolValues.Version;
            string was = Node;
            Node = PanelCharacter();
            if (Node != null) lastCharacter = Node;
            if (Node != was) { listed = layersListed = defsListed = null; Garment = null; lastWeights.text = ""; }
            bool has = Node != null, alone = has && ctx.Selection.Count <= 1;
            none.style.display = has ? DisplayStyle.None : DisplayStyle.Flex;
            primary.style.display = has && ctx.Selection.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            nodeName.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            nodeName.text = has ? ctx.Model.Find(Node)?.Label ?? "" : "";
            foreach (var x in characterOnly)
            {
                x.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
                x.SetEnabled(alone);
            }
            setupFlaps.SetValueWithoutNotify(removeFlaps);
            setupAvoid.SetValueWithoutNotify(avoidOthers);
            var scene = ClothValues.Scene(ctx.Ops.ClothWorldBlock);
            voxel.SetDisplay(scene.Voxel == ClothValues.VoxelFine ? 1 : 0, false);
            resettleAuto.SetValueWithoutNotify(scene.ResettleAuto);
            ShowTool();
            if (!has) return;
            ReadGarments();
            var block = DrapeCalls.Block(ctx, Node);
            var ms = block?.Masks ?? new ClothMaskSet();
            string[] now = { ms.AppliedUpper, ms.AppliedLower, ms.AppliedBra };
            for (int m = 0; m < 3; m++) masks[m].SetDisplay(Array.IndexOf(maskStates, now[m]), false);
            BeginDefinitions();
            ReadGarmentValues(block);
            ReadLayers(block);
            ReadDefinitions();
            undress.ReadValues(GarmentRow());
        }

        /// <summary>The row of the chosen garment, or null.</summary>
        DrapeGarmentRow GarmentRow() => Garment.HasValue ? garments.FirstOrDefault(g => g.Key.Equals(Garment.Value)) : null;

        // the worn garments and the chosen one
        void ReadGarments()
        {
            var before = Garment;
            garments.Clear();
            garments.AddRange(DrapeCalls.Garments(ctx, Node));
            if (Garment.HasValue && !garments.Any(g => g.Key.Equals(Garment.Value))) Garment = null;
            if (!Garment.HasValue && garments.Count > 0)
                Garment = (garments.FirstOrDefault(g => g.State == DrapeCalls.StateCloth) ?? garments.FirstOrDefault(g => g.State == DrapeCalls.StateNotCloth) ?? garments[0]).Key;
            if (!Nullable.Equals(before, Garment)) lastWeights.text = "";   // the re-paint's result line belongs to the garment it was made for
            var sb = new StringBuilder();
            foreach (var g in garments) sb.Append(g.Part).Append('/').Append(g.Renderer).Append('/').Append(g.State).Append('/').Append(g.Key.Equals(Garment ?? default) ? "*" : "").Append(';');
            string now = sb.ToString();
            var row = garments.FirstOrDefault(g => Garment.HasValue && g.Key.Equals(Garment.Value));
            makeButton.SetEnabled(row != null && row.State == DrapeCalls.StateNotCloth);
            takeBackButton.SetEnabled(row != null && (row.State == DrapeCalls.StateCloth || row.State == DrapeCalls.StateLive));
            resetButton.SetEnabled(row != null && row.State == DrapeCalls.StateCloth);
            if (now == listed) return;
            listed = now;
            garmentsList.Clear();
            Dictionary<string, string> shared = null;
            for (int i = 0; i < garments.Count; i++)
            {
                var g = garments[i];
                var key = g.Key;
                var b = new Button(() => { if (!Garment.HasValue || !Garment.Value.Equals(key)) lastWeights.text = ""; Garment = key; listed = defsListed = null; MarkDirty(); }) { name = "drape-garment-" + i, text = GarmentText(ctx, g) };
                b.AddToClassList("hs-drape__garment");
                if (Garment.HasValue && key.Equals(Garment.Value)) b.AddToClassList(InspectorUi.RowSelected);
                if (g.State == DrapeCalls.StateHidden || g.State == DrapeCalls.StateUnreadable) b.AddToClassList(InspectorUi.Dim);
                if (g.Why != null) b.tooltip = UnreadableTip(ctx, g);
                garmentsList.Add(b);
                // (7.4) the pieces a still drape stops (spec 13): read only when the list changes and only for a cloth garment; no line when there is none
                if (g.State != DrapeCalls.StateCloth) continue;
                shared ??= new Dictionary<string, string>(StringComparer.Ordinal);
                if (!shared.TryGetValue(g.Part, out var text)) shared[g.Part] = text = ChainsCalls.SharedBonesText(ctx, Node, g.Part);
                if (text == null) continue;
                var sl = new Label(text) { name = "drape-garment-" + i + "-shared" };
                sl.AddToClassList("hs-drape__status");
                garmentsList.Add(sl);
            }
        }

        ClothDefinition DefinitionOf(ClothPartEntry e)
        {
            if (e == null) return null;
            var res = ctx.Model.File?.Res;
            if (e.Def == null) return ClothEdits.DefinitionOf(e, res, out _);   // the defaults of the key: nothing to read
            if (defs.TryGetValue(e.Def, out var d)) return d;
            if (!defsBefore.TryGetValue(e.Def, out d)) d = ClothEdits.DefinitionOf(e, res, out _);
            if (d != null) defs[e.Def] = d;   // a missing or unreadable blob is looked for again on the next read
            return d;
        }

        // a read of the values begins: the definitions the last one used stay at hand, the others go
        void BeginDefinitions()
        {
            (defs, defsBefore) = (defsBefore, defs);
            defs.Clear();
            var res = ctx.Model.File?.Res;
            if (res != defsRes)
            {
                defsRes = res;
                defsBefore.Clear();
            }
        }

        // the chosen garment's values as they act (the entry over its definition over the defaults)
        void ReadGarmentValues(CharaCloth block)
        {
            var e = Garment.HasValue ? block?.Find(Garment.Value) : null;
            var d = DefinitionOf(e);
            var v = e != null ? ClothValues.Part(e.Values, d?.Values, d?.Layer, e.Part) : new ClothPartValues();
            GarmentValues = e != null ? v : null;
            foreach (var r in rows)
            {
                r.Show(v);
                r.SetEnabled(e != null);
            }
            int removed = d?.RemovedCount ?? 0;
            flapsToggle.SetValueWithoutNotify(removed > 0);
            flapsToggle.SetEnabled(e != null);
            flapsCount.text = removed > 0 ? removed.ToString("N0", CultureInfo.InvariantCulture) : "";
            flapsRemove.SetEnabled(e != null);
            flapsRestore.SetEnabled(e != null && removed > 0);
            sources.SetDisplay(DrapeCalls.WeightSources.ToList().IndexOf(SourceNow), false);
        }

        // the character's cloth garments by layer, inner first
        void ReadLayers(CharaCloth block)
        {
            var list = new List<(ClothPartEntry e, int layer)>();
            if (block != null)
                foreach (var e in block.AppliedParts())
                {
                    var d = DefinitionOf(e);
                    list.Add((e, ClothValues.Part(e.Values, d?.Values, d?.Layer, e.Part).Layer));
                }
            var order = list.Select((x, i) => (x.e, x.layer, i)).OrderBy(x => x.layer).ThenBy(x => x.i).Select(x => x.e).ToList();
            var sb = new StringBuilder();
            foreach (var x in list) sb.Append(x.e.Part).Append('/').Append(x.e.Renderer).Append('=').Append(x.layer).Append(';');
            string now = sb.ToString();
            if (now == layersListed) return;
            layersListed = now;
            layersList.Clear();
            var keys = order.Select(e => e.Key).ToList();
            for (int i = 0; i < order.Count; i++)
            {
                int at = i;
                var line = new VisualElement { name = "drape-layer-" + i };
                line.AddToClassList("hs-drape__line");
                var t = new Label(order[i].Part + "  " + order[i].Renderer) { name = "drape-layer-" + i + "-name" };
                t.AddToClassList("hs-drape__text");
                line.Add(t);
                var up = new Button(() => MoveLayer(keys, at, -1)) { name = "drape-layer-" + i + "-up", text = "▲" };
                up.AddToClassList("hs-drape__btn");
                up.SetEnabled(i > 0);
                Loc.Tooltip(up, "drape.layer.inner");
                line.Add(up);
                var down = new Button(() => MoveLayer(keys, at, 1)) { name = "drape-layer-" + i + "-down", text = "▼" };
                down.AddToClassList("hs-drape__btn");
                down.SetEnabled(i < order.Count - 1);
                Loc.Tooltip(down, "drape.layer.outer");
                line.Add(down);
                layersList.Add(line);
            }
        }

        void MoveLayer(List<ClothGarmentKey> innerFirst, int at, int by)
        {
            int to = at + by;
            if (Node == null || to < 0 || to >= innerFirst.Count) return;
            var l = new List<ClothGarmentKey>(innerFirst);
            (l[at], l[to]) = (l[to], l[at]);
            layersListed = null;
            Apply(DrapeCalls.Layers(ctx, Node, l));
        }

        // what moves without the model: read while the panel shows
        void ReadState()
        {
            ShowTool();
            if (Node == null) return;
            var cp = DrapeCalls.Part(ctx);
            var f = cp?.DrapeField(Node, true) ?? new DrapeFieldInfo();
            bool baking = f.State == "baking", ready = f.State == "ready";
            // the character moves: the line asks to stop it (no bake of a pose that moves); standing still: the field
            bool plays = cp != null && cp.Plays(Node);
            FieldText(plays ? PauseText()
                : ready ? ctx.L10n.Get("drape.field.ready")
                : baking ? ctx.L10n.Format("drape.field.baking", Mathf.FloorToInt(Mathf.Clamp01(f.Progress) * 100f))
                : ctx.L10n.Get("drape.field.none"));
            Shown(bakeButton, ref bakeShown, !plays && !ready && !baking);
            Shown(cancelButton, ref cancelShown, baking);
            AutoBakeNow(cp, f, plays);
            var last = cp?.LastResettle(Node);
            lastSettle.text = last == null ? "" : ctx.L10n.Format(last.Settled ? "drape.last.settled" : "drape.last.open", last.Steps.ToString("N0", CultureInfo.InvariantCulture),
                NumberText.Of(last.Ms / 1000.0, "0.00"));
            var cov = cp?.Coverage(Node);
            bool unavailable = cov != null && (cov.Upper.State == "unavailable" || cov.Lower.State == "unavailable" || cov.Bra.State == "unavailable");
            maskNote.style.display = unavailable ? DisplayStyle.Flex : DisplayStyle.None;
            ReadGarments();
            Subscribe(cp);
            undress.ReadState(GarmentRow());
            look.Read(GarmentRow());
        }

        // «Pause to drape», with the pause key when the keymap binds one
        string PauseText()
        {
            string keys = ctx.Keys?.ChordText(ActionIds.TimePause) ?? "";
            string t = ctx.L10n.Get(DrapeTool.StatusPause);
            return keys.Length > 0 ? t + " (" + keys + ")" : t;
        }

        void FieldText(string t)
        {
            if (fieldLine.text == t) return;
            fieldLine.text = t;
            FieldChanges++;
        }

        void Shown(VisualElement e, ref bool? was, bool on)
        {
            if (was == on) return;
            was = on;
            e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            FieldChanges++;
        }

        // one bake by the panel itself for a character standing still for 0.5 s whose field is not baked or of another pose (not after a cancel: the user's), once per
        // still period (shared with a running drape tool: ClothPart.AutoBakeDue marks the period)
        void AutoBakeNow(ClothPart cp, DrapeFieldInfo f, bool plays)
        {
            if (!AutoBake || cp == null || plays || (f.State != "none" && f.State != "stale") || !HasStill()) return;
            if (!cp.AutoBakeDue(Node)) return;
            AutoBakes++;
            var r = DrapeCalls.Bake(ctx, Node);
            if (!r.Ok) ctx.ShowResult(r);
        }

        // the store's rows of the chosen garment, newest first
        void ReadDefinitions()
        {
            if (!Garment.HasValue)
            {
                if (defsListed != "") { defsListed = ""; defList.Clear(); }
                return;
            }
            var defs = DrapeCalls.DefRows(ctx, Garment.Value);
            var sb = new StringBuilder();
            foreach (var d in defs) sb.Append(d.No).Append(';');
            string now = Garment.Value.Renderer + "|" + sb;
            if (now == defsListed) return;
            defsListed = now;
            defList.Clear();
            if (defs.Count == 0)
            {
                var n0 = InspectorUi.Note("drape.def.none");
                n0.name = "drape-def-none";
                defList.Add(n0);
            }
            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i];
                int no = d.No;
                var line = new VisualElement { name = "drape-def-" + i };
                line.AddToClassList("hs-drape__line");
                var t = new Label(no + "  " + d.Name + "  " + d.Created.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)) { name = "drape-def-" + i + "-name" };
                t.AddToClassList("hs-drape__text");
                line.Add(t);
                Btn(line, "drape-def-" + i + "-apply", "drape.def.apply", () => OnGarment(k => DrapeCalls.DefApply(ctx, Node, k, no)));
                Btn(line, "drape-def-" + i + "-delete", "drape.def.delete", () => { defsListed = null; Apply(DrapeCalls.DefDelete(ctx, no)); });
                defList.Add(line);
            }
        }
    }
}
