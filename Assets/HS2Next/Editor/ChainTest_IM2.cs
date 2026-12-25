// ChainTest IM2 (spec 19.2, = IB1 on the runtime instance): Step 0's 18 census samples (78 components of two or more particles) built from the install's
// bundles at the origin, each component run by the runtime's ChainInstance (its own value mapping, StepAlone: 60 frames a second of 8 substeps, lateral
// off as IB1) against the HS2 chain (a frame-locked DynamicBoneStage, one step a 60-Hz tick) under Step 0's still pose and canonical shake; within Step 0's
// tolerance counted for the product's substep fit and, in the same run, spec 11.1's continuous fit (the lead's ruling of 13:29) and 7.1's minimal chain.
// origin: ChainBench.cs (K's Samples, RunA, Step 0's metrics and tolerance), copied by the lead's rulings of 2026-11-17; a later cleanup may merge them.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Content;
using HS2Next.Motion;
using HS2Next.Motion.DynamicBones;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class ChainTest
{
    static readonly (string part, string label, string root)[] Im2Samples =
    {
        ("300|illusion.hs2#0|p_c_hair_b_01_03", "vanilla back hair p_c_hair_b_01_03", null),
        ("300|illusion.hs2#1|p_c_hair_b_02_00", "vanilla back hair p_c_hair_b_02_00", null),
        ("300|illusion.hs2#2|p_c_hair_b_03_01", "vanilla back hair p_c_hair_b_03_01", null),
        ("241|illusion.hs2#4|p_cf_bot_skirt_pleat1", "vanilla skirt p_cf_bot_skirt_pleat1", null),
        ("240|illusion.hs2#1|p_cf_top_onepiece1", "vanilla one-piece p_cf_top_onepiece1", null),
        ("351|illusion.hs2#38|p_acs_ribon00", "ribbon p_acs_ribon00", null),
        ("300|cunihinx.ravensb#630|p_c_hair_b_ravensb", "longest hair strand", "HBN_RMC01"),
        ("300|.0.k1t0k1tn.HAIR.Straight2#6660012|Straight2", "heaviest hair Straight2", null),
        ("301|com.boy2239.hairssf46#46|boy2239hairf46", "heaviest single component", "NPC Head [Head]"),
        ("300|cunihinx.allison#143|p_c_hair_b_allison", "a tree", "hair left d 2"),
        ("352|illusion.hs2#3|p_acs_ear_cristal1", "a zero-length segment", "joint1"),
        ("352|rose.earrings#0|Heart earring", "a scaled bone", "Bone"),
        ("241|sjjpl_top_031-2#385031|sjjpl_top_031", "mod skirt ring", null),
        ("301|illusion.hs2#5|p_c_hair_f_05_00", "front hair in heavy use", null),
        ("302|illusion.hs2#1|p_c_hair_s_01_00", "side hair in heavy use", null),
        ("300|illusion.hs2#11|p_c_hair_b_12_02", "BR-Chan hair:back", null),
        ("301|illusion.hs2#50|p_c_hair_f_37_00", "BR-Chan hair:front", null),
        ("301|illusion.hs2#2|p_c_hair_f_02_00", "HERO107 hair:front", null),
    };

    sealed class Im2Motion
    {
        public string Kind;
        static float Ss(float u) { u = math.saturate(u); return u * u * (3f - 2f * u); }
        public float3 T(float t) => Kind == "shake" ? new float3(Ss((t - 0.5f) / 0.15f), 0, 0) : float3.zero;
        public float3 Apply(float t, float3 x) => x + T(t);
    }

    struct Im2Shake { public float Peak, Over, Settle; }

    /// <summary>One component of a sample at the origin: a pivot, the item (clothes chains on p_cf_anim by bone name, as K's bench), the component's chain.</summary>
    sealed class Im2Rig : IDisposable
    {
        public GameObject Pivot, Item, Skeleton;
        public DynamicBoneStage Stage;
        public DynamicBoneChain Chain;
        public void Dispose() { foreach (var g in new[] { Item, Skeleton, Pivot }) if (g) Object.DestroyImmediate(g); }
    }

    static GameObject im2Anim;

    static List<global::DynamicBone> Im2Components(ContentCatalog gd, string part, string root, out string why)
    {
        var p = CensusPrefab(gd, part, out why);
        if (!p) return null;
        var item = Object.Instantiate(p);
        try
        {
            var l = new List<global::DynamicBone>();
            var all = item.GetComponentsInChildren<global::DynamicBone>(true);
            for (int i = 0; i < all.Length; i++) l.Add(all[i]);
            return l;
        }
        finally { Object.DestroyImmediate(item); }
    }

    static Im2Rig Im2Make(ContentCatalog gd, string part, int index, bool faithful = false)
    {
        var p = CensusPrefab(gd, part, out _);
        var r = new Im2Rig { Pivot = new GameObject("chaintest_im2") };
        r.Item = Object.Instantiate(p);
        r.Item.transform.SetParent(r.Pivot.transform, false);
        var dbs = r.Item.GetComponentsInChildren<global::DynamicBone>(true);
        int cat = int.Parse(part.Split('|')[0]);
        if (cat >= 240 && cat <= 247)
        {
            if (!im2Anim) im2Anim = gd.LoadAsset<GameObject>("studio/base/00.unity3d", "p_cf_anim") ?? gd.LoadAsset<GameObject>("chara/oo_base.unity3d", "p_cf_anim");
            r.Skeleton = Object.Instantiate(im2Anim);
            var an = r.Skeleton.GetComponent<Animator>(); if (an) an.enabled = false;
            r.Skeleton.transform.SetParent(r.Pivot.transform, false);
            var body = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (var t in r.Skeleton.GetComponentsInChildren<Transform>(true)) if (!body.ContainsKey(t.name)) body[t.name] = t;
            foreach (var db in dbs)
            {
                if (db.m_Root && body.TryGetValue(db.m_Root.name, out var rt)) db.m_Root = rt;
                if (db.m_Exclusions != null) db.m_Exclusions = db.m_Exclusions.Select(t => t && body.TryGetValue(t.name, out var b) ? b : t).ToList();
                if (db.m_notRolls != null) db.m_notRolls = db.m_notRolls.Select(t => t && body.TryGetValue(t.name, out var b) ? b : t).ToList();
            }
        }
        r.Stage = new DynamicBoneStage(new DynamicBoneOptions { FrameLocked = true, FaithfulAnimatePhysics = faithful });   // the reference: off (K's IB1)
        r.Chain = r.Stage.Add(dbs[index], DynamicBoneCategory.Other, colliderList: new List<MonoBehaviour>());
        return r;
    }

    static List<float3[]> Im2Hs2(ContentCatalog gd, string part, int index, Im2Motion mot, float seconds, bool faithful = false)
    {
        using var r = Im2Make(gd, part, index, faithful);
        r.Stage.ApplySwitches();
        var traj = new List<float3[]>();
        int ticks = (int)math.round(seconds / Dt);
        for (int k = 1; k <= ticks; k++)
        {
            float t = k * Dt;
            r.Pivot.transform.position = (Vector3)mot.T(t);
            r.Stage.Step(new MotionFrame(Dt, Dt, t, k));
            var x = new float3[r.Chain.ParticleCount];
            for (int i = 0; i < x.Length; i++) x[i] = r.Chain.Position(i);
            traj.Add(x);
        }
        return traj;
    }

    /// <summary>The runtime instance on the component (lateral off, as IB1); <paramref name="continuous"/>: spec 11.1's fit. Rest, tips and length out.</summary>
    static List<float3[]> Im2Mine(ContentCatalog gd, string part, int index, Im2Motion mot, float seconds, bool continuous, out float3[] rest, out List<int> tips, out float length)
    {
        using var r = Im2Make(gd, part, index);
        var ch = new ChainInstance(null, "hair:back");
        bool was = ChainInstance.ContinuousFitForTests;
        ChainInstance.ContinuousFitForTests = continuous;
        try
        {
            var e = new ClothChainEntry { Part = "hair:back", Ref = "", Values = ClothValueSet.From(new JObject { ["lateral"] = 0 }) };
            ch.Build(new List<DynamicBoneChain> { r.Chain }, e);
            rest = ch.State.A.ToArray();
            tips = ch.Strands.Select(s => s.Particles[s.Particles.Length - 1]).ToList();
            length = 0f;
            var path = new float[rest.Length];
            for (int i = 0; i < rest.Length; i++) { int p = ch.ParentOf(i); path[i] = p < 0 ? 0f : path[p] + math.distance(rest[i], rest[p]); length = math.max(length, path[i]); }
            var sv = ClothValues.Scene(null);
            var traj = new List<float3[]>();
            int ticks = (int)math.round(seconds / Dt);
            for (int k = 1; k <= ticks; k++)
            {
                float t = k * Dt;
                r.Pivot.transform.position = (Vector3)mot.T(t);
                ch.StepAlone(sv.Substeps, sv, t);
                traj.Add(ch.State.X.ToArray());
            }
            return traj;
        }
        finally { ChainInstance.ContinuousFitForTests = was; ch.Dispose(); }
    }

    /// <summary>7.1's minimal chain on the same rest (K's RunA).</summary>
    static List<float3[]> Im2A(float3[] rest, IList<int> parent, Im2Motion mot, float seconds)
    {
        var np = new NativeArray<int>(parent.ToArray(), Allocator.TempJob);
        var pos = new NativeArray<float3>(rest, Allocator.TempJob);
        ClothSim sim;
        try { sim = new ClothSim(ClothGraph.BuildChain(np, pos)); }
        finally { np.Dispose(); pos.Dispose(); }
        using var c = new ClothCollision();
        var traj = new List<float3[]>();
        try
        {
            sim.State.SetChainReach(sim.Graph, 0.2f);
            var prm = ClothParams.Defaults;
            prm.Substeps = 8; prm.StepDt = Dt; prm.ChainBendCompliance = 1e-3f; prm.ContactOffset = 0.01f; prm.Thickness = 0.02f; prm.SelfCollision = false;
            var a = new NativeArray<float3>(rest.Length, Allocator.TempJob);
            try
            {
                int ticks = (int)math.round(seconds / Dt);
                for (int k = 0; k <= ticks; k++)
                {
                    float t = k * Dt;
                    for (int i = 0; i < rest.Length; i++) a[i] = mot.Apply(t, rest[i]);
                    sim.State.MoveAnchors(a, prm.WakeMove);
                    ClothSolver.AnchorsOut(sim.State, c, prm);
                    ClothSolver.ContactTargets(sim.State, c, prm);
                    if (k == 0) { sim.State.ResetToAnchors(); continue; }
                    sim.Step(c, prm);
                    traj.Add(sim.State.X.ToArray());
                }
            }
            finally { a.Dispose(); }
        }
        finally { sim.Dispose(); }
        return traj;
    }

    static Im2Shake Im2Metrics(float3[] rest, List<int> tips, float length, List<float3[]> traj, Im2Motion mot, float stop)
    {
        float L = math.max(length, 1e-3f);
        float tol = math.max(0.02f * L, 0.01f);
        var r = new Im2Shake();
        for (int k = 0; k < traj.Count; k++)
        {
            float t = (k + 1) * Dt;
            foreach (int i in tips)
            {
                float3 dev = traj[k][i] - mot.Apply(t, rest[i]);
                float m = math.length(dev);
                r.Peak = math.max(r.Peak, m);
                if (t > stop)
                {
                    r.Over = math.max(r.Over, dev.x);
                    if (m > tol) r.Settle = t - stop;
                }
            }
        }
        return r;
    }

    static float Im2Still(float3[] a, float3[] b, IList<int> parent)
    {
        float e = 0f;
        for (int i = 0; i < Math.Min(a.Length, b.Length); i++) if (parent[i] >= 0) e = math.max(e, math.distance(a[i], b[i]));
        return e;
    }

    static bool Im2Within(float length, float still, Im2Shake c, Im2Shake h)
    {
        float L = math.max(length, 1e-3f);
        bool s = still <= math.max(0.02f, 0.02f * L);
        bool o = math.abs(c.Over - h.Over) <= math.max(0.05f, 0.3f * math.abs(h.Over));
        bool t = (c.Settle <= 0.1f && h.Settle <= 0.1f) || (h.Settle > 0f && c.Settle / h.Settle >= 0.67f && c.Settle / h.Settle <= 1.5f) || math.abs(c.Settle - h.Settle) <= 0.05f;
        return s && o && t;
    }

    static void Headless_K_Im2()
    {
        Group("IM2", "the census samples on the runtime instance within the tolerance of the HS2 chain (= IB1 on the instance): the substep fit, the continuous fit, 7.1's chain", () =>
        {
            var gd = BenchDb();
            var still = new Im2Motion { Kind = "none" }; var shake = new Im2Motion { Kind = "shake" };
            int comps = 0, wSub = 0, wCon = 0, wA = 0, wFaith = 0;
            float stillMax = 0f;
            var rows = new List<string>();
            foreach (var (part, label, onlyRoot) in Im2Samples)
            {
                var dbs = Im2Components(gd, part, onlyRoot, out string why);
                if (dbs == null) { Check("IM2 sample " + label, false, why); continue; }
                for (int idx = 0; idx < dbs.Count; idx++)
                {
                    List<int> parent;
                    string rootName;
                    using (var probe = Im2Make(gd, part, idx))
                    {
                        if (probe.Chain.ParticleCount < 2) continue;
                        rootName = probe.Chain.RootName;
                        parent = Enumerable.Range(0, probe.Chain.ParticleCount).Select(i => probe.Chain.Parent(i)).ToList();
                    }
                    if (onlyRoot != null && rootName != onlyRoot) continue;
                    comps++;
                    var hs2Still = Im2Hs2(gd, part, idx, still, 3f);
                    var hs2Shake = Im2Hs2(gd, part, idx, shake, 3.5f);
                    var subStill = Im2Mine(gd, part, idx, still, 3f, false, out var rest, out var tips, out float length);
                    var hs = Im2Metrics(rest, tips, length, hs2Shake, shake, 0.65f);
                    float sSub = Im2Still(subStill.Last(), hs2Still.Last(), parent);
                    var sub = Im2Metrics(rest, tips, length, Im2Mine(gd, part, idx, shake, 3.5f, false, out _, out _, out _), shake, 0.65f);
                    float sCon = Im2Still(Im2Mine(gd, part, idx, still, 3f, true, out _, out _, out _).Last(), hs2Still.Last(), parent);
                    var con = Im2Metrics(rest, tips, length, Im2Mine(gd, part, idx, shake, 3.5f, true, out _, out _, out _), shake, 0.65f);
                    float sA = Im2Still(Im2A(rest, parent, still, 3f).Last(), hs2Still.Last(), parent);
                    var a = Im2Metrics(rest, tips, length, Im2A(rest, parent, shake, 3.5f), shake, 0.65f);
                    bool ws = Im2Within(length, sSub, sub, hs), wc = Im2Within(length, sCon, con, hs), wa = Im2Within(length, sA, a, hs);
                    if (ws) wSub++; if (wc) wCon++; if (wa) wA++;
                    // the faithful AnimatePhysics reference (named hair.updateMode): printed beside, not judged
                    var fStill = Im2Hs2(gd, part, idx, still, 3f, true);
                    var fShake = Im2Metrics(rest, tips, length, Im2Hs2(gd, part, idx, shake, 3.5f, true), shake, 0.65f);
                    if (Im2Within(length, Im2Still(subStill.Last(), fStill.Last(), parent), sub, fShake)) wFaith++;
                    stillMax = math.max(stillMax, sSub);
                    rows.Add($"{label} #{idx} ({rootName}, {parent.Count} p, L {F(length, 2)}): still {F(sSub)} / {F(sCon)} / {F(sA)}; over {F(sub.Over)} / {F(con.Over)} / {F(a.Over)} vs {F(hs.Over)}; settle {F(sub.Settle, 2)} / {F(con.Settle, 2)} / {F(a.Settle, 2)} vs {F(hs.Settle, 2)}; within {ws} / {wc} / {wa}");
                }
            }
            foreach (var r in rows) Info(r);
            Check($"the substep fit on the runtime instance: {wSub} of {comps} within (>= 66 of 78), the largest still error {F(stillMax)} <= 0.02; the continuous fit {wCon} of {comps} (reported); against the faithful AnimatePhysics reference {wFaith} of {comps} (named, hair.updateMode); 7.1's chain {wA} of {comps} (control: 0)",
                  comps == 78 && wSub >= 66 && stillMax <= 0.02f && wA == 0, "");
        });
    }
}
