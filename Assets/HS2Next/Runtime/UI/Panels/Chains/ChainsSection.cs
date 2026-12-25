// The section «Hair physics» in the character's State tab (18.2): collapsed by default, after «Cloth»; a row per part of the character
// that has chains (hair, clothes with chains such as a skirt, accessories with chains) with the part's name, the two-way switch «Game» / «New physics» (one entry «Hair
// physics»), «Open in panel» and, under «New physics», the status line («New physics · N chains · M points · neighbours: …»; «Showing the game's swing» while the
// panel's comparison runs; a part whose settings are kept for another item says so). A character without chains shows «This character has nothing that swings.». It
// reads only while it is open and on a panel, so a closed section reads nothing and holds no subscriber.
// Element names: section-chains.section, chains-section, chains-section-list, chains-section-<p> (-name, -switch, -game, -new, -open, -status), chains-section-none;
// <p> = the part key's tag (ChainsCalls.Tag: hair:back -> hair-back).
using System.Collections.Generic;
using System.Text;
using HS2Next.UI.Core;
using HS2Next.UI.Widgets;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public sealed class ChainsSection : VisualElement
    {
        public const string TitleKey = "chains.section";
        public const string FoldName = "section-" + TitleKey;
        const long RefreshMs = 250;

        // open or closed, across rebuilds of the inspector
        static bool open;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => open = false;

        readonly UiContext ctx;
        readonly string node;
        readonly Foldout fold;
        VisualElement list;
        Label none;
        string listed;
        readonly List<(ChainsPartRow row, SegmentedButtons sw, Label status)> shown = new List<(ChainsPartRow, SegmentedButtons, Label)>();
        IVisualElementScheduledItem ticking;

        /// <summary>Reads of the parts so far (tests: none while the section is closed).</summary>
        public int Reads { get; private set; }
        public Foldout Fold => fold;

        public ChainsSection(UiContext ctx, string node)
        {
            this.ctx = ctx;
            this.node = node;
            name = "chains-section";
            DrapeUiModule.Style(this);
            fold = InspectorUi.Section(TitleKey, open, FoldName);
            fold.RegisterValueChangedCallback(OnFold);
            Add(fold);
            RegisterCallback<AttachToPanelEvent>(_ => Listen(open));
            RegisterCallback<DetachFromPanelEvent>(_ => Listen(false));
            if (open) Build();
        }

        void OnFold(ChangeEvent<bool> e)
        {
            if (e.target != fold) return;
            open = e.newValue;
            if (open) Build();
            Listen(open && panel != null);
        }

        void Build()
        {
            if (list != null) return;
            list = new VisualElement { name = "chains-section-list" };
            fold.Add(list);
            none = InspectorUi.Note("chains.none");
            none.name = "chains-section-none";
            none.style.display = DisplayStyle.None;
            fold.Add(none);
        }

        void Listen(bool on)
        {
            ticking?.Pause();
            if (!on) return;
            Read();
            if (ticking == null) ticking = schedule.Execute(Read).Every(RefreshMs);
            else ticking.Resume();
        }

        /// <summary>Reads the parts and their states now (the rows are rebuilt only when the parts or their switches change).</summary>
        public void Read()
        {
            if (list == null) return;
            Reads++;
            var rows = ChainsCalls.Parts(ctx, node);
            var sb = new StringBuilder();
            foreach (var r in rows) sb.Append(r.Part).Append('/').Append(r.Ref).Append('/').Append(r.On ? 1 : 0).Append(r.Missing ? 1 : 0).Append(';');
            var nd = rows.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (none.style.display != nd) none.style.display = nd;
            string now = sb.ToString();
            if (now != listed)
            {
                listed = now;
                list.Clear();
                shown.Clear();
                foreach (var r in rows) list.Add(Row(r));
            }
            foreach (var (row, sw, status) in shown) Status(row, sw, status);
        }

        void Status(ChainsPartRow row, SegmentedButtons sw, Label status)
        {
            sw.SetDisplay(row.On ? 1 : 0, false);
            string t = ChainsCalls.StatusText(ctx, row, row.On ? ChainsCalls.Instance(ctx, node, row.Part) : null);
            if (status.text != (t ?? "")) status.text = t ?? "";
            var d = t != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (status.style.display != d) status.style.display = d;
        }

        VisualElement Row(ChainsPartRow r)
        {
            string id = "chains-section-" + ChainsCalls.Tag(r.Part);
            var box = new VisualElement { name = id };
            var l = new VisualElement { name = id + "-line" };
            l.AddToClassList("hs-drape__line");
            var t = new Label(ChainsCalls.PartName(ctx, r.Part)) { name = id + "-name", tooltip = ChainsCalls.PartTip(r) };
            t.AddToClassList("hs-drape__text");
            if (r.Chains == 0) t.AddToClassList(InspectorUi.Dim);   // an entry kept for another item: no chains to switch now
            l.Add(t);
            var sw = Switch(ctx, id, r, () => node, Read);
            l.Add(sw);
            string part = r.Part;
            var b = Loc.Button("chains.part.open", () => ChainsUiModule.Show(ctx)?.Choose(node, part));
            b.name = id + "-open";
            l.Add(b);
            box.Add(l);
            var status = new Label { name = id + "-status" };
            status.AddToClassList("hs-drape__status");
            box.Add(status);
            shown.Add((r, sw, status));
            Status(r, sw, status);
            return box;
        }

        /// <summary>
        /// The two-way switch of a part (the section's and the panel's): «Game» (hair.use off) and «New physics» (hair.use on), one entry «Hair physics»; a click on the
        /// state the part is in does nothing. Element names: &lt;id&gt;-switch, &lt;id&gt;-game, &lt;id&gt;-new.
        /// </summary>
        internal static SegmentedButtons Switch(UiContext ctx, string id, ChainsPartRow r, System.Func<string> node, System.Action after)
        {
            var sw = new SegmentedButtons(new[] { "", "" }) { name = id + "-switch" };
            sw.Buttons[0].name = id + "-game";
            sw.Buttons[1].name = id + "-new";
            Loc.Bind(sw.Buttons[0], "chains.part.game", (e, s) => { ((Button)e).text = s; e.tooltip = s; });
            Loc.Bind(sw.Buttons[1], "chains.part.new", (e, s) => { ((Button)e).text = s; e.tooltip = s; });
            sw.SetDisplay(r.On ? 1 : 0, false);
            sw.SetEnabled(r.Chains > 0 || r.On);
            string part = r.Part;
            sw.Selected += i =>
            {
                bool want = i == 1;
                string n = node();
                if (n == null) return;
                var now = ChainsCalls.Parts(ctx, n).Find(x => x.Part == part);
                if (now != null && now.On == want) { sw.SetDisplay(want ? 1 : 0, false); return; }
                ctx.ShowResult(ChainsCalls.Use(ctx, n, part, want));
                after?.Invoke();
            };
            return sw;
        }
    }
}
