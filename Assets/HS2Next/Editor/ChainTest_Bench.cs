// ChainTest, the runtime instance without a character (census parts built from the install's bundles at the origin, moved rigidly): the gravity's rest
// cancellation against the chain's build (IM9g, the lead's ruling of 2026-11-17 14:0x) and notRolls (IM7).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Content;
using HS2Next.Motion;
using HS2Next.Motion.DynamicBones;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class ChainTest
{
    /// <summary>A census part at the origin under a pivot, its enabled DynamicBones as chains of a frame-locked stage (no colliders).</summary>
    sealed class BenchRig : IDisposable
    {
        public GameObject Pivot, Item;
        public DynamicBoneStage Stage;
        public List<DynamicBoneChain> Chains = new List<DynamicBoneChain>();

        public static BenchRig Make(ContentCatalog gd, string part, out string why)
        {
            var prefab = CensusPrefab(gd, part, out why);
            if (!prefab) return null;
            var r = new BenchRig { Pivot = new GameObject("chaintest_pivot") };
            r.Item = Object.Instantiate(prefab);
            r.Item.transform.SetParent(r.Pivot.transform, false);
            r.Stage = new DynamicBoneStage(new DynamicBoneOptions { FrameLocked = true, FaithfulAnimatePhysics = false });   // the reference
            foreach (var db in r.Item.GetComponentsInChildren<global::DynamicBone>(true))
            {
                if (!db.enabled) continue;
                var c = r.Stage.Add(db, DynamicBoneCategory.Other, colliderList: new List<MonoBehaviour>());
                if (c.ParticleCount >= 2) r.Chains.Add(c);
            }
            return r;
        }

        public void Dispose()
        {
            if (Item) Object.DestroyImmediate(Item);
            if (Pivot) Object.DestroyImmediate(Pivot);
        }
    }

    /// <summary>A rig with one notRoll: root - a - skip (notRoll) - b - c, the bones 0.5 apart downwards with a bend at the skipped bone.</summary>
    static BenchRig SyntheticNotRoll()
    {
        var r = new BenchRig { Pivot = new GameObject("chaintest_notroll") };
        r.Item = new GameObject("rig");
        r.Item.transform.SetParent(r.Pivot.transform, false);
        Transform Bone(string n, Transform p, Vector3 at, Vector3 euler)
        {
            var t = new GameObject(n).transform;
            t.SetParent(p, false);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(euler);
            return t;
        }
        var root = Bone("root", r.Item.transform, Vector3.zero, Vector3.zero);
        var a = Bone("a", root, new Vector3(0f, -0.5f, 0f), new Vector3(0f, 0f, 10f));
        var skip = Bone("skip", a, new Vector3(0f, -0.5f, 0f), new Vector3(0f, 0f, 25f));
        var b = Bone("b", skip, new Vector3(0.1f, -0.4f, 0f), Vector3.zero);
        Bone("c", b, new Vector3(0f, -0.5f, 0f), Vector3.zero);
        var db = r.Item.AddComponent<global::DynamicBone>();
        db.m_Root = root;
        db.m_notRolls = new List<Transform> { skip };
        db.m_Damping = 0.1f; db.m_Elasticity = 0.1f; db.m_Stiffness = 0.1f; db.m_Inert = 0f; db.m_Radius = 0.05f;
        db.m_Colliders = new List<MonoBehaviour>();
        r.Stage = new DynamicBoneStage(new DynamicBoneOptions { FrameLocked = true });
        var c = r.Stage.Add(db, DynamicBoneCategory.Other, colliderList: new List<MonoBehaviour>());
        if (c.ParticleCount >= 2) r.Chains.Add(c);
        return r;
    }

    static ContentCatalog benchDb;
    static ContentCatalog BenchDb() => benchDb ??= CardResolveTest.BuildDb(new System.Text.StringBuilder());

    /// <summary>The HS2 chain's particles after <paramref name="ticks"/> 60-Hz steps with the pivot held at <paramref name="rot"/>.</summary>
    static List<float3> Hs2Still(BenchRig r, Quaternion rot, int ticks)
    {
        r.Stage.ApplySwitches();
        r.Pivot.transform.rotation = rot;
        for (int k = 1; k <= ticks; k++) r.Stage.Step(new MotionFrame(Dt, Dt, k * Dt, k));
        var l = new List<float3>();
        foreach (var c in r.Chains) for (int i = 0; i < c.ParticleCount; i++) l.Add(c.Position(i));
        return l;
    }

    /// <summary>The new chain on the same part: an instance built after the pivot turned, stepped <paramref name="frames"/> frames of 8 substeps.
    /// <paramref name="ftl"/>: null the product's settings (StepAlone); a value: the same frame as StepAlone (restore, activation with its jump reset,
    /// the pose, the values, the kernel's step, the port) with ChainSettings.FtlDamping set to it (IM9g, the lead's ruling of 2026-11-17 23:1x).</summary>
    static List<float3> NewStill(BenchRig r, Quaternion rot, int frames, bool ownBuild, float? ftl = null)
    {
        r.Pivot.transform.rotation = rot;
        var ch = new ChainInstance(null, "hair:back");
        var sv = ClothValues.Scene(null);
        bool was = ChainInstance.OwnBuildRotationForTests;
        ChainInstance.OwnBuildRotationForTests = ownBuild;
        try
        {
            ch.Build(r.Chains, null);
            for (int f = 1; f <= frames; f++)
            {
                if (ftl == null) { ch.StepAlone(sv.Substeps, sv, f * Dt); continue; }
                ch.Restore();
                ch.SetActive(true);
                ch.ReadPose();
                ch.UpdateValues();
                var s = ch.Settings(sv);
                s.FtlDamping = ftl.Value;
                ChainSolver.Step(ch.State, s, ch.Collision, null, sv.Substeps, f * Dt);
                ch.WriteBones();
            }
            var l = new List<float3>();
            for (int i = 0; i < ch.State.Count; i++) l.Add(ch.State.X[i]);
            return l;
        }
        finally { ChainInstance.OwnBuildRotationForTests = was; ch.Dispose(); }
    }

    static void Headless_G_Bench()
    {
        Group("IM9g", "gravity's rest cancellation against the chain's build: a part with m_Gravity, turned 90 degrees since its build, rests where the HS2 chain rests", () =>
        {
            const string part = "300|illusion.hs2#60|p_c_hair_b_40_00";
            var gd = BenchDb();
            var turned = Quaternion.Euler(90f, 0f, 0f);
            // judged with the kernel's follow-the-leader term off (ChainSettings.FtlDamping 0, the lead's ruling of 2026-11-17 23:1x): the subject is the gravity
            // cancellation by the build rotation; K6's FTL term shifts a still pose under gravity by itself, printed beside as 'FTL static shift (named)'
            List<float3> hs2, mine, own, product;
            using (var a = BenchRig.Make(gd, part, out string why)) { if (a == null) { Check("the part " + part, false, why); return; } hs2 = Hs2Still(a, turned, 240); }
            using (var b = BenchRig.Make(gd, part, out _)) mine = NewStill(b, turned, 240, false, 0f);
            using (var c = BenchRig.Make(gd, part, out _)) own = NewStill(c, turned, 240, true, 0f);
            using (var e = BenchRig.Make(gd, part, out _)) product = NewStill(e, turned, 240, false);
            double dMine = 0, dOwn = 0, dProduct = 0;
            int n = Math.Min(hs2.Count, Math.Min(mine.Count, Math.Min(own.Count, product.Count)));
            for (int i = 0; i < n; i++)
            {
                dMine = Math.Max(dMine, math.distance(hs2[i], mine[i])); dOwn = Math.Max(dOwn, math.distance(hs2[i], own[i]));
                dProduct = Math.Max(dProduct, math.distance(hs2[i], product[i]));
            }
            Measure($"IM9g FTL static shift (named): the product's settings (FtlDamping {F(ChainSettings.Defaults.FtlDamping, 2)}) rest {F(dProduct)} from the HS2 chain's still pose (FtlDamping 0: {F(dMine)})");
            Check($"turned 90 degrees after the build: the new chain's still pose within 0.02 of the HS2 chain's, FtlDamping 0 (present: against the instance's own build rotation {F(dOwn)} > 0.05)",
                  n > 0 && hs2.Count == mine.Count && dMine <= 0.02 && dOwn > 0.05, $"{n} particles, worst {F(dMine)}");
        });

        Group("IM7", "notRolls: a skipped bone's child keeps its parent particle; the parent bone points at it through the skipped bone (1e-3)", () =>
        {
            // the census's notRoll entries (S0-1: 11 parts) name objects outside their prefabs (missing references): none acts, so the rig is
            // synthetic: a root, a bone, a skipped (notRoll) bone, its child and grandchild, built by the HS2 chain's own builder
            foreach (var part in new[] { "synthetic" })
            {
                using var r = SyntheticNotRoll();
                var ch = new ChainInstance(null, "clothes:top");
                try
                {
                    ch.Build(r.Chains, null);
                    var sv = ClothValues.Scene(null);
                    int skipped = 0, checkedBones = 0;
                    double worst = 0;
                    for (int f = 1; f <= 90; f++)
                    {
                        r.Pivot.transform.position = new Vector3(f > 30 ? 1f : 0f, 0f, 0f);
                        ch.StepAlone(sv.Substeps, sv, f * Dt);
                    }
                    for (int k = 0; k < ch.BoneCount; k++)
                    {
                        int p = ch.ParentOf(k);
                        if (p < 0 || !ch.Bone(k) || !ch.Bone(p) || ch.Bone(k).parent == ch.Bone(p)) continue;
                        skipped++;
                        if (ch.ChildCount(p) != 1 || !ch.PortWritten(p)) continue;
                        ch.Segment(p, out var bone, out var seg, out _);
                        worst = Math.Max(worst, (bone.normalized - seg.normalized).magnitude);
                        checkedBones++;
                    }
                    Info($"{part}: {ch.Particles} particles, {skipped} children of a skipped bone, {checkedBones} parent bones checked");
                    if (skipped == 0) continue;
                    Check($"{part}: every child of a skipped bone keeps its parent particle ({skipped} > 0) and its written parent bone points at it within 1e-3 ({checkedBones} checked)",
                          checkedBones > 0 && worst <= 1e-3, $"worst {G(worst)}");
                    return;
                }
                finally { ch.Dispose(); }
            }
            Check("a census part with notRolls among the three named", false);
        });
    }
}
