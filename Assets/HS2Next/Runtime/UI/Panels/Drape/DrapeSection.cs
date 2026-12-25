// The section «Cloth» in the character's State tab: collapsed by default, a row per worn garment (clothes and accessories) with its state and «Make cloth» or «Take back»,
// (7.3) «Take off» on a still cloth garment (disabled while a take-off of the character runs) and «Put back on» on a garment its clothes state hides, and «Open in
// panel». (7.4) Under a still cloth garment whose chains hold bones other renderers are weighted to, a line names those renderers («These pieces stop swinging
// while this garment is cloth: …»; none otherwise). It reads only while it is open and on a panel, so a closed section reads nothing and holds no subscriber.
// Element names: section-drape.section, drape-section-list, drape-section-row-<i> (-name, -make, -takeback, -takeoff, -putbackon), drape-section-row-<i>-shared,
// drape-section-none, drape-section-open.
using System.Collections.Generic;
using System.Text;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public sealed class DrapeSection : VisualElement
    {
        public const string TitleKey = "drape.section";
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
        IVisualElementScheduledItem ticking;

        /// <summary>Reads of the garments so far (tests: none while the section is closed).</summary>
        public int Reads { get; private set; }
        public Foldout Fold => fold;

        public DrapeSection(UiContext ctx, string node)
        {
            this.ctx = ctx;
            this.node = node;
            name = "drape-section";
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
            list = new VisualElement { name = "drape-section-list" };
            fold.Add(list);
            none = InspectorUi.Note("drape.noGarments");
            none.name = "drape-section-none";
            fold.Add(none);
            var b = Loc.Button("drape.openPanel", () => DrapeUiModule.Show(ctx));
            b.name = "drape-section-open";
            fold.Add(b);
        }

        void Listen(bool on)
        {
            ticking?.Pause();
            if (!on) return;
            Read();
            if (ticking == null) ticking = schedule.Execute(Read).Every(RefreshMs);
            else ticking.Resume();
        }

        void Read()
        {
            if (list == null) return;
            Reads++;
            var rows = DrapeCalls.Garments(ctx, node);
            var sb = new StringBuilder();
            foreach (var r in rows) sb.Append(r.Part).Append('/').Append(r.Renderer).Append('/').Append(r.State).Append(';');
            sb.Append(DrapeUndress.TakingOff(node) ? "taking off" : "");
            none.style.display = rows.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            string now = sb.ToString();
            if (now == listed) return;
            listed = now;
            list.Clear();
            Dictionary<string, string> shared = null;
            for (int i = 0; i < rows.Count; i++)
            {
                list.Add(Row(i, rows[i]));
                // (7.4) the pieces a still drape stops, read only when the list changes and only for a cloth garment
                if (rows[i].State != DrapeCalls.StateCloth) continue;
                shared ??= new Dictionary<string, string>(System.StringComparer.Ordinal);
                if (!shared.TryGetValue(rows[i].Part, out var text)) shared[rows[i].Part] = text = ChainsCalls.SharedBonesText(ctx, node, rows[i].Part);
                if (text == null) continue;
                var l = new Label(text) { name = "drape-section-row-" + i + "-shared" };
                l.AddToClassList("hs-drape__status");
                list.Add(l);
            }
        }

        VisualElement Row(int i, DrapeGarmentRow r)
        {
            string id = "drape-section-row-" + i;
            var l = new VisualElement { name = id };
            l.AddToClassList("hs-drape__line");
            var t = new Label(DrapePanel.GarmentText(ctx, r)) { name = id + "-name" };
            t.AddToClassList("hs-drape__text");
            if (r.Why != null) t.tooltip = DrapePanel.UnreadableTip(ctx, r);
            l.Add(t);
            var key = r.Key;
            if (r.State == DrapeCalls.StateNotCloth)
            {
                var b = Loc.Button("drape.make", () =>
                {
                    var res = DrapeCalls.MakeCloth(ctx, node, key, DrapePanel.RemoveFlaps, DrapePanel.AvoidOthers);
                    ctx.ShowResult(res);
                    // the inner flaps go when the field is ready: their own entry, whose result is shown as the panel shows it
                    if (res != null && res.Ok && res.Value is DrapeMakeResult made)
                        foreach (var f in made.Flaps) f.WhenDone(x => { if (x.Result != null) ctx.ShowResult(x.Result); });
                    Read();
                });
                b.name = id + "-make";
                l.Add(b);
            }
            else if (r.State == DrapeCalls.StateCloth || r.State == DrapeCalls.StateLive)
            {
                var b = Loc.Button("drape.takeBack", () => { ctx.ShowResult(DrapeCalls.TakeBack(ctx, node, key)); Read(); });
                b.name = id + "-takeback";
                l.Add(b);
                if (r.State == DrapeCalls.StateCloth)
                {
                    // (7.3) the take-off runs as the panel's does; its line «Taking off… n %» and «Cancel» are in the panel
                    var off = Loc.Button("drape.takeoff", () => { DrapeUndress.TakeOff(ctx, node, key); Read(); });
                    off.name = id + "-takeoff";
                    Loc.Tooltip(off, "drape.takeoff.hint");
                    off.SetEnabled(!DrapeUndress.TakingOff(node));
                    l.Add(off);
                }
            }
            else
            {
                t.AddToClassList(InspectorUi.Dim);   // hidden by its clothes state, or a mesh that cannot be read: greyed, its tooltip says why
                if (r.State == DrapeCalls.StateHidden)
                {
                    // (7.3) its clothes state is off or half: «Put back on» sets it on (one entry «Clothes»)
                    var on = Loc.Button("drape.putBackOn", () => { ctx.ShowResult(DrapeCalls.PutBackOn(ctx, node, key.Part)); Read(); });
                    on.name = id + "-putbackon";
                    l.Add(on);
                }
            }
            return l;
        }
    }
}
