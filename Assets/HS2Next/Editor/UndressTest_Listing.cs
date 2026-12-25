// UndressTest: OD10's listing part (the lead's review addition 1, ruled 02:59): cloth.parts of every part with its renderers by name, and every boundary
// loop of every garment of the two targets' own outfits and of the trial outfit of 17.6 worn by BR-Chan (WARN "development input absent" for a missing
// mod), each with its edges, island and its particle count, centre, radius, extent along its axis, the nearest body parts and the body field's signed
// distance at its centre in the undraped shape at the baked pose (Idle_00 at time 0, still). Report only: the lead sets the opening rule from it.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>The trial outfit of 17.6 (7.2's trial outfit): (ref member, guid, id).</summary>
    internal static readonly (string path, string guid, int id, string what)[] TrialOutfit =
    {
        ("coord.clothes.top.item", "stp3.jmsdf.summer.female", 78320301, "the JMSDF summer uniform's top"),
        ("coord.clothes.bottom.item", "stp3.jmsdf.summer.female", 78320303, "the JMSDF summer uniform's skirt"),
        ("coord.clothes.innerTop.item", "DMC.LessNippyBras", 1, "the bra"),
        ("coord.clothes.innerBottom.item", "illusion.hs2", 1, "the base-game shorts"),
        ("coord.clothes.pantyhose.item", "com.3dh9527.pantyhose", 77777, "the pantyhose"),
        ("coord.clothes.shoes.item", "illusion.hs2", 4, "the base-game pumps"),
    };

    /// <summary>OD1's terms (the lead's 04:03 (4)): the exact openings of the active renderers of the two targets' own outfits ("name" for a loop,
    /// "name[band]*" for the main band), in any order.</summary>
    static readonly Dictionary<string, string[]> Od1Expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["BR-Chan|o_bot_h2mcon_a"] = new[] { "waist[band]*" },
        ["BR-Chan|o_top_h2main_2_t_a"] = new[] { "hem[band]*", "sleeve_L", "sleeve_R" },
        ["BR-Chan|o_top_h2main_2_b_a"] = new[] { "hem[band]*" },
        ["BR-Chan|o_shorts_a"] = new[] { "waist[band]*", "leg_L", "leg_R" },
        ["BR-Chan|o_bra_a"] = new[] { "hem[band]*", "neck" },
        ["BR-Chan|o_panst_garter1"] = new[] { "waist[band]*", "hem" },
        ["BR-Chan|o_socks_thigh1"] = new[] { "leg_L", "leg_R" },
        ["BR-Chan|cf_shoes_himoboots"] = new[] { "leg_L", "leg_R" },
        ["BR-Chan|cf_shoes_himoboots_op01"] = new string[0],
        ["HERO107|o_top_01_cm"] = new[] { "hem[band]*", "neck", "sleeve_L", "sleeve_R" },
        ["HERO107|o_bot_01_cm"] = new[] { "waist[band]*", "leg_L", "leg_R" },
        ["HERO107|o_shoes_01_cm"] = new string[0],
    };

    static void Headless_A_Listing()
    {
        string id = Want("OD10L") ? "OD10L" : "OD1";
        Group(id, "the listing: cloth.parts and every boundary loop of the targets' outfits and the trial outfit, named on the character; OD1's terms on the targets' own (the lead's 04:03 (4))", () =>
        {
            ListOne("BR-Chan's own outfit", h => BrChan(h, physics: false), "BR-Chan");
            ListOne("HERO107's own outfit", h => Hero(h, physics: false), "HERO107");
            ListOne("the trial outfit of 17.6 worn by BR-Chan", h =>
            {
                string br = BrChan(h, physics: false);
                Idle(h, br);
                int put = 0;
                foreach (var (path, guid, id, what) in TrialOutfit)
                {
                    string r = TrialRef(h, br, path, guid, id);
                    if (r == null) { Warn($"development input absent: {what} ({guid}#{id}) is not in the catalogue; it is not worn"); continue; }
                    var op = h.Ops.ChangeItem(new[] { br }, "appearance." + path, r);
                    if (op != null && !op.Ok) { Warn($"{what}: {path} {r}: {op.Code} {op.Message}"); continue; }
                    put++;
                }
                h.Rt.ApplyNow();
                h.Frames(3);
                Info($"the trial outfit: {put} of {TrialOutfit.Length} items worn");
                return br;
            });
        });
    }

    /// <summary>
    /// OD1's panel variant (R4; the lead's ruling 10:2x): her (his) root at (0, 10, 0), every garment OD1 names made cloth by the panel's «Make cloth» (masks,
    /// avoidOthers, the inner flaps removed); judged: the same named openings as OD1's terms; printed (not judged against the plain variant's): particles,
    /// strays, islands, each opening's particles and a band's sectors, centre to the trunk and radius.
    /// </summary>
    static void Headless_A2_ListingPanel()
    {
        Group("OD1", "the panel variant: root (0, 10, 0), each garment OD1 names made cloth by «Make cloth»: the same named openings; the counts printed", () =>
        {
            foreach (var who in new[] { "BR-Chan", "HERO107" })
            {
                var h = NewHost();
                try
                {
                    string k = who == "BR-Chan" ? BrChan(h, physics: false) : Hero(h, physics: false);
                    Idle(h, k);
                    var worn = h.Part.Worn(k) ?? new List<ClothWornPart>();
                    var keys = new List<(string part, string renderer)>();
                    foreach (var p in worn)
                        foreach (var w in p.Renderers)
                            if (w.Readable && Od1Expected.ContainsKey(who + "|" + w.Renderer)) keys.Add((p.Part, w.Renderer));
                    Info($"OD1 [panel] {who}: garments made cloth by «Make cloth»: {string.Join(", ", keys.Select(x => x.part + " " + x.renderer))}");
                    bool first = true;
                    foreach (var (part, rn) in keys) { PanelCloth(h, k, part, rn, first); first = false; }
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    int judged = 0;
                    foreach (var (part, rn) in keys)
                    {
                        var key = Worn(h, k, part, rn)?.Key;
                        var inst = key == null ? null : Inst(h, k, key.Value);
                        if (inst?.Sim == null) { Check($"OD1 [panel] {who} {rn}: an instance", false, "none"); continue; }
                        var all = h.Part.Openings(k, inst.Key, all: true);
                        var g = inst.Sim.Graph;
                        int strays = StrayMask(inst).Count(s => s);
                        var got = all.Where(x => x.Opening).Select(x => x.Name + (x.Kind == ClothOpeningKinds.Band ? "[band]" : "") + (x.Main ? "*" : "")).OrderBy(x => x, StringComparer.Ordinal).ToList();
                        var want = Od1Expected[who + "|" + rn].OrderBy(x => x, StringComparer.Ordinal).ToList();
                        Info($"OD1 [panel] {who} {rn}: {g.ParticleCount} particles (strays {strays}), islands {g.IslandCount}, loops listed {all.Count}; openings " +
                             string.Join(", ", all.Where(x => x.Opening).Select(x => x.Name + (x.Kind == ClothOpeningKinds.Band ? $"[band {x.Particles.Length}, sectors {x.Sectors}, centre to the trunk {F(x.CentreToTrunk, 3)}, radius {F(x.Radius, 3)}]" : $"#{x.Loop} ({x.Edges} edges)") + (x.Main ? "*" : ""))));
                        // the lead's 10:53 (1): every opening the plain variant names is found by name (a missing one printed); further openings printed (ON13)
                        var left = new List<string>(got);
                        var missing = new List<string>();
                        foreach (var w in want) { if (!left.Remove(w)) missing.Add(w); }
                        var extraLoops = all.Where(x => x.Opening && x.Kind != ClothOpeningKinds.Band).Select(x => x.Name + (x.Main ? "*" : "") + "#" + x.Loop + " (" + x.Edges + " edges)").ToList();
                        Info($"OD1 [panel] {who} {rn}: found beyond the plain variant's names [{string.Join(", ", left)}]; every loop opening with its edges [{string.Join(", ", extraLoops)}]; missing [{string.Join(", ", missing)}]");
                        Check($"OD1 [panel] {who} {rn}: every opening of [{string.Join(", ", want)}] is found by name (further ones printed, not judged; present: loops listed {all.Count})", missing.Count == 0, "got [" + string.Join(", ", got) + "], missing [" + string.Join(", ", missing) + "]");
                        judged++;
                    }
                    Check($"OD1 [panel] {who}: every garment OD1 names was made cloth and judged (present: {judged})", judged == keys.Count && judged > 0, $"{judged} of {keys.Count}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    /// <summary>The catalogue's ref of a row of the list a ref member offers: guid (case ignored) and id; null when absent.</summary>
    static string TrialRef(Host h, string k, string path, string guid, int id)
    {
        var r = h.Call(new { cmd = "chara.edit.list", key = k, path, limit = 10000 });
        if (r.Value<bool?>("ok") != true) { Info($"chara.edit.list {path}: {Short(h.LastText)}"); return null; }
        var rows = (r["rows"] as JArray) ?? (r["result"]?["rows"] as JArray);
        if (rows == null) return null;
        string want = "#" + id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var row in rows)
        {
            string rf = (string)row["ref"];
            if (rf == null || !rf.EndsWith(want, StringComparison.Ordinal)) continue;
            string g = rf.Substring(0, rf.Length - want.Length);
            if (string.Equals(g, guid, StringComparison.OrdinalIgnoreCase)) return rf;
        }
        return null;
    }

    /// <summary>One character on a fresh host (Idle_00 at 0, still): cloth.parts, every readable worn renderer made cloth (undraped), the field, the loops.</summary>
    static void ListOne(string title, Func<Host, string> make, string od1 = null)
    {
        var h = NewHost();
        try
        {
            string k = make(h);
            if (k == null) { Check(title + ": the character", false, "not loaded"); return; }
            Idle(h, k);
            h.Frames(3);
            Info("");
            Info($"#### {title} (node {k})");
            var pr = h.Ok(new { cmd = "cloth.parts", key = k }, title + ": cloth.parts");
            var rows = (pr["parts"] as JArray) ?? (pr["result"]?["parts"] as JArray) ?? new JArray();
            var r = h.Rt.FindChara(k);
            var smrs = r?.Root ? r.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true) : new SkinnedMeshRenderer[0];
            Info($"cloth.parts: {rows.Count} rows");
            foreach (var row in rows)
            {
                string rn = (string)row["renderer"];
                var smr = rn == null ? null : smrs.FirstOrDefault(s => s.name == rn);
                Info($"  {row["part"]} | {rn ?? "(chains only)"} | ref {row["ref"]} | category {row["category"]} | vertices {row["vertices"]} | readable {row["readable"]} | chains {row["chains"]} | active {(smr ? smr.gameObject.activeInHierarchy.ToString() : "-")}");
            }
            // every readable renderer of every clothes part as a still instance (undraped)
            var worn = h.Part.Worn(k) ?? new List<ClothWornPart>();
            var keys = new List<ClothGarmentKey>();
            foreach (var p in worn)
            {
                if (ClothPartKeys.KindOf(p.Part) != ClothPartKeys.Kind.Clothes) continue;
                foreach (var w in p.Renderers) if (w.Readable) keys.Add(w.Key);
            }
            Edit(h, k, b =>
            {
                foreach (var key in keys) if (ClothEdits.Use(b, key, ClothPartEntry.ModeStill, null, out string why) == null) return why;
                return null;
            });
            h.Frames(2);
            var field = BakeField(h, k);
            if (field == null) return;
            Info($"the body field 0.05: dims {field.Dims.x} x {field.Dims.y} x {field.Dims.z}, origin {V((Vector3)field.Origin)}, band {G(field.Band)}");
            var c = h.Part.CharaState(k);
            int listed = 0;
            foreach (var inst in c.Instances.OrderBy(i => i.Key.Part, StringComparer.Ordinal).ThenBy(i => i.Key.Renderer, StringComparer.Ordinal))
            {
                if (inst.Sim == null) { Info($"{inst.Key.Part} {inst.Key.Renderer}: no instance ({string.Join("; ", inst.Findings)})"); continue; }
                var all = h.Part.Openings(k, inst.Key, all: true);
                var g = inst.Sim.Graph;
                var loops = ClothOpenings.Loops(g);
                int counted = Enumerable.Range(0, loops.IslandSize.Length).Count(i => ClothOpenings.Counted(loops, i));
                var sizes = loops.IslandSize.Select((n, i) => (n, i)).OrderByDescending(x => x.n).Take(6).Select(x => $"{x.i}:{x.n}");
                bool active = inst.Smr && inst.Smr.gameObject.activeInHierarchy;
                Info("");
                Info($"== {inst.Key.Part} {inst.Key.Renderer} (active {active}): {g.ParticleCount} particles, {inst.RenderVertexCount} render vertices, islands {loops.IslandSize.Length} (largest {loops.LargestIslandSize}, counted {counted}; biggest {string.Join(" ", sizes)}), boundary edges {loops.BoundaryEdges}, open chains {loops.OpenChains}, loops {all.Count} (>= 8 edges {all.Count(x => x.Edges >= 8)}, candidates {all.Count(x => x.Candidate)}), openings (03:21 + 03:36 + 03:40) {all.Count(x => x.Opening)}: {string.Join(", ", all.Where(x => x.Opening).Select(x => x.Name + (x.Kind == ClothOpeningKinds.Band ? "[band " + x.Particles.Length + "]" : "#" + x.Loop) + (x.Main ? "*" : "") + "/" + x.Hold + "/" + x.Sense))}");
                // OD1 (the targets' own outfits, active renderers) and the bands' sectors (the trial outfit: fewer than 12 stops at the lead)
                if (active && Want("OD1"))
                {
                    string saved = current;
                    current = "OD1";
                    var got = all.Where(x => x.Opening).Select(x => x.Name + (x.Kind == ClothOpeningKinds.Band ? "[band]" : "") + (x.Main ? "*" : "")).OrderBy(x => x, StringComparer.Ordinal).ToList();
                    if (od1 != null && Od1Expected.TryGetValue(od1 + "|" + inst.Key.Renderer, out var want))
                    {
                        var w = want.OrderBy(x => x, StringComparer.Ordinal).ToList();
                        Check($"OD1 {od1} {inst.Key.Renderer}: the openings are exactly [{string.Join(", ", w)}] (present: loops listed {all.Count})", got.SequenceEqual(w), "got [" + string.Join(", ", got) + "]");
                    }
                    foreach (var b in all.Where(x => x.Kind == ClothOpeningKinds.Band && x.Opening))
                    {
                        bool ok = b.Sectors >= 12 && b.CentreToTrunk <= 0.5f && b.Radius >= 0.5f && b.Radius <= 2.0f;
                        string line = $"{inst.Key.Renderer}'s band: {b.Particles.Length} particles, sectors {b.Sectors} of 16, centre to the trunk {F(b.CentreToTrunk, 3)}, radius {F(b.Radius, 3)}";
                        if (od1 != null) Check($"OD1 {od1} {line}: >= 12 sectors, centre within 0.5 of the trunk, radius 0.5-2.0", ok, "");
                        else if (b.Sectors < 12) Warn($"the trial outfit: {line}: fewer than 12 sectors (stops at the lead)");
                        else Info("the trial outfit: " + line + (ok ? "" : " (centre or radius outside OD1's terms)"));
                    }
                    current = saved;
                }
                foreach (var o in all)
                {
                    if (o.Kind == ClothOpeningKinds.Band)
                    {
                        Info($"  BAND: wrap {o.WrapNear} of {o.WrapOf} counted particles nearest the trunk (needs max(50, 10 %)); " + (o.Opening
                            ? $"{o.Name} main, {o.Particles.Length} particles within {F(o.BandWidth, 1)} of each sector's extreme (overall end s {F(o.BandEnd, 3)}), sectors {o.Sectors} of 16, island {o.Island} ({o.IslandSize}), centre {V(o.Centre)} ({F(o.CentreToTrunk, 3)} from the trunk), radius to the trunk {F(o.Radius, 4)}, sense {o.Sense}, path at {F(o.PathAt, 3)} of {F(o.PathLength, 3)} (remaining {F(o.Remaining, 3)}), axis {V(o.Axis, 3)}, left {o.Left}, hold {o.Hold}"
                            : "no band (the garment does not wrap the trunk): no main"));
                        listed++;
                        continue;
                    }
                    string fd = float.IsNaN(o.FieldDistance) ? "n/a" : (o.FieldClamped ? (o.FieldDistance < 0 ? "<= " : ">= ") : "") + F(o.FieldDistance, 4);
                    Info($"  loop {o.Loop} from {o.Particles[0]}: {o.Edges} edges, island {o.Island} ({o.IslandSize}, counted {o.Counted}), candidate {o.Candidate}, centre {V(o.Centre)}, radius {F(o.Radius, 4)}, q {F(o.Q, 3)}, chain {o.Chain ?? "-"}, segment {o.Segment ?? "-"}, cross {(float.IsNaN(o.CrossDistance) ? "-" : F(o.CrossDistance, 3))} (r {F(o.CrossDistance / Math.Max(1e-6f, o.SourceRadius), 2)}), in the band {o.InBand}, name {o.Name ?? "-"}, sense {o.Sense ?? "-"}, path at {F(o.PathAt, 3)} of {F(o.PathLength, 3)} (remaining {F(o.Remaining, 3)}), axis {V(o.Axis, 3)}, left {o.Left}, nearest {o.Part} {F(o.PartDistance, 3)}, field at the centre {fd}, opening {o.Opening}, main {o.Main}, hold {o.Hold ?? "-"}");
                    listed++;
                }
            }
            Check($"{title}: loops listed (present: instances {c.Instances.Count}, loops {listed})", listed > 0, $"keys made cloth {keys.Count}");
        }
        finally { h.Dispose(); }
    }
}
