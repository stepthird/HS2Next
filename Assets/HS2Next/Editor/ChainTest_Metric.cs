// ChainTest.metric (IX1-IX7 and the acceptance line IA1, a -Full row, 19.2, 19.3; package T): the share of chain points
// inside the body and inside the clothes, the HS2 chains first and then every chain part under hair physics in the same process, on BR-Chan, HERO107 and
// the chain-rich variant (spec 4.1) over Idle_00, dance_00 and Chair_A (60 frames, then 12 moments 20 frames apart) and the two still poses of IX5, each
// from five start offsets (0, 0.2, 0.4, 0.6, 0.8 s; the stills at 0.5 + the offset): IX4, IX5 and IA1 are judged on the means over the offsets, every
// offset's value and the spread printed (the lead's ruling of 2026-11-18 06:4x: a single deterministic sample is not a valid measure of a chaotic strand).
//   ChainTest.RunMetric  headless, edit mode (AppCore.ForTests hosts, frames pumped by hand); report Spike/out/chain/chain_metric_report.txt
// The metric is its own code path (the lead's ruling 3): at every moment the posed body field is baked again from the character's body and head (7.1's
// BodyField at voxel 0.05, the renderers skinned with the bones and blend shapes of that moment, the cloth state's own BodyParts) and the worn garments are
// skinned on the CPU from their bones (BakeMesh does not skin under -nographics); it never calls the solver's SkinnedField, GarmentSurface or ChainSurfaces.
// Points: every simulated particle of every active chain (not the roots) and the midpoint of its segment to its parent; for the HS2 chains their positions
// as the HS2 stage left them, for hair physics the bones as drawn after the port (a tip at its parent's transform and end offset; the spec's drawn chain, the lead's ruling of
// 2026-11-17 23:3x; XOut and X printed in IXd). The same code counts both. Step 0's probe (the
// spec's Appendix A) is the method's source. Numbers only: no image is written.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HS2Next.ClothKernel;
using HS2Next.Motion.DynamicBones;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static partial class ChainTest
{
    const float MxVoxel = 0.05f;
    const float MxBodyTol = 0.0125f;          // half of 7.1's skin offset, above the field's p99 error at 0.05 (spec 4.2)
    const float MxCellSlack = 0.5f;           // percentage points a cell or a category may stand above the HS2 chains' (IX4, IX5, IA1)
    const int MxWarm = 60, MxMoments = 12, MxApart = 20, MxStillFrames = 120;
    // the start offsets of every animation and still pose (s; the lead's ruling of 2026-11-18 06:4x); each its own deterministic pass
    static readonly float[] MxOffsets = { 0f, 0.2f, 0.4f, 0.6f, 0.8f };
    static string MxOff(int oi) => MxOffsets[oi].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    // Step 0's baseline (S0-2, spec 4.2), the HS2 chains over the three animations: either share in percent per fixture; IX2 within +-1 point
    static readonly (string fixture, double either)[] MxBaseline = { ("BR-Chan", 0.00), ("HERO107", 0.81), ("chain-rich", 7.07) };
    // Step 0's numbers of 7.1's minimal chain (S0-2): IX6 is reported from them (ZQ96 (a): the minimal chain is replaced; no code of it is left to run)
    static readonly (string fixture, string text)[] MxMinimal7_1 =
    {
        ("BR-Chan", "body 12.37 % / clothes 1.89 % / either 14.27 %"), ("HERO107", "body 0.58 % / clothes 0.12 % / either 0.69 %"),
        ("chain-rich", "body 13.75 % / clothes 9.90 % / either 23.65 %"),
    };
    static readonly (int g, int c, int n, string name)[] MxAnims = { (19, 0, 0, "Idle_00"), (11, 5, 0, "dance_00"), (19, 1, 11, "Chair_A") };
    static readonly (int g, int c, int n, string name)[] MxStills = { (19, 0, 0, "Idle_00 still"), (19, 1, 11, "Chair_A still") };

    static readonly MethodInfo MxBodyPartsM = typeof(ClothChara).GetMethod("BodyParts", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly MethodInfo MxBodyRenderersM = typeof(ClothChara).GetMethod("BodyRenderers", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo MxSmrF = typeof(ClothWornRenderer).GetField("Smr", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    struct MxPt { public Vector3 X; public string Cat; public bool Mid; public HashSet<Transform> Bones; }

    sealed class MxGarment { public string Part, Name; public SkinnedMeshRenderer Smr; public HashSet<Transform> Bones; public Vector3[] V; public int[] T; public Bounds B; }

    /// <summary>Counts of one population: points, inside the body (d &lt; -0.0125), under the skin (d &lt; 0), inside the clothes (not inside the body).</summary>
    sealed class MxTally
    {
        public long Points, Body, Skin, Clothes;
        public long Either => Body + Clothes;
        public double Share => Points == 0 ? 0 : 100.0 * Either / Points;
        public void Add(bool body, bool skin, bool clothes) { Points++; if (body) Body++; if (skin) Skin++; if (clothes) Clothes++; }
        public void Add(MxTally o) { Points += o.Points; Body += o.Body; Skin += o.Skin; Clothes += o.Clothes; }
        static string P(long a, long n) => n == 0 ? "-" : F(100.0 * a / n, 2) + " %";
        public string Text() => $"points {Points}: body {Body} ({P(Body, Points)}), under the skin {Skin} ({P(Skin, Points)}), clothes {Clothes} ({P(Clothes, Points)}), either {Either} ({P(Either, Points)})";
    }

    /// <summary>One chain kind's counts on one fixture: per cell (an animation or a still pose), per category, the whole.</summary>
    sealed class MxRun
    {
        public readonly Dictionary<string, MxTally> Cells = new Dictionary<string, MxTally>(StringComparer.Ordinal);
        public readonly Dictionary<string, MxTally> Cats = new Dictionary<string, MxTally>(StringComparer.Ordinal);
        public readonly MxTally Anim = new MxTally(), All = new MxTally();
        public int Bakes, Moments;
        // per start offset (MxOffsets): the same counts of that offset's pass alone; the judged values are the means of their shares
        public MxRun[] Offsets;
        public long InsideGarment, Simulated;     // IX7: particles left inside a garment at the moments, of the simulated particles counted
        public MxTally Cell(string c) { if (!Cells.TryGetValue(c, out var t)) Cells[c] = t = new MxTally(); return t; }
        public MxTally Cat(string c) { if (!Cats.TryGetValue(c, out var t)) Cats[c] = t = new MxTally(); return t; }
        // (IXd, printed, not judged; the lead's diagnostic of 2026-11-17 23:2x) the same shares on the kernel's output copy XOut and on the simulated X,
        // and per segment the distance between the drawn child and its XOut particle, by category
        public MxRun DiagXOut, DiagX;
        public readonly Dictionary<string, List<float>> Gaps = new Dictionary<string, List<float>>(StringComparer.Ordinal);
    }

    /// <summary>One chain instance's points of one kind: 0 the kernel's output copy XOut (what the metric judges), 1 the bones as drawn after the port (a
    /// particle's transform, a tip at its parent's transform and end offset), 2 the simulated X. Gaps (kind 1 only): |drawn - XOut| of every particle.</summary>
    static List<MxPt> MxPointsOf(Host h, string k, int kind, Dictionary<string, List<float>> gaps)
    {
        var l = new List<MxPt>();
        var cs = Chara(h, k);
        if (cs == null) return l;
        foreach (var ch in cs.Chains)
        {
            if (!ch.Active || ch.State == null) continue;
            var bones = new Dictionary<int, HashSet<Transform>>();
            int n = ch.State.Count;
            var p3 = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                if (kind == 0) p3[i] = ch.State.XOut[i];
                else if (kind == 2) p3[i] = ch.State.X[i];
                else
                {
                    var t = i < ch.BoneCount ? ch.Bone(i) : null;
                    if (t) p3[i] = t.position;
                    else
                    {
                        int pi = ch.ParentOf(i);
                        var c = ch.Chains[ch.ChainOf(i)];
                        var pt = pi >= 0 && pi < ch.BoneCount ? ch.Bone(pi) : null;
                        p3[i] = pt ? pt.TransformPoint(c.EndOffset(ch.LocalIndex(i))) : (Vector3)ch.State.XOut[i];
                    }
                }
            }
            for (int i = 0; i < n; i++)
            {
                int p = ch.ParentOf(i);
                if (p < 0) continue;
                int ci = ch.ChainOf(i);
                var c = ch.Chains[ci];
                if (!bones.TryGetValue(ci, out var bs)) bones[ci] = bs = MxBonesOf(c);
                string cat = c.Category.ToString();
                l.Add(new MxPt { X = p3[i], Cat = cat, Bones = bs });
                l.Add(new MxPt { X = 0.5f * (p3[i] + p3[p]), Cat = cat, Mid = true, Bones = bs });
                if (kind == 1 && gaps != null)
                {
                    if (!gaps.TryGetValue(cat, out var g)) gaps[cat] = g = new List<float>();
                    g.Add(Vector3.Distance(p3[i], ch.State.XOut[i]));
                }
            }
        }
        return l;
    }

    // ------------------------------------------------------------ the field and the garments (Step 0's path)

    static BodyField MxBake(ClothChara cs)
    {
        var owned = new List<IDisposable>();
        try
        {
            var parts = (List<BodyFieldPart>)MxBodyPartsM.Invoke(cs, new object[] { owned });
            return parts == null || parts.Count == 0 ? null : BodyField.Bake(parts, MxVoxel);
        }
        finally { foreach (var d in owned) d.Dispose(); }
    }

    static List<MxGarment> MxGarments(Host h, string k)
    {
        var l = new List<MxGarment>();
        foreach (var p in h.Part.Worn(k) ?? new List<ClothWornPart>())
        {
            if (!p.Part.StartsWith("clothes", StringComparison.Ordinal)) continue;   // accessories are not clothes here (spec 4.2)
            foreach (var w in p.Renderers)
            {
                var smr = MxSmrF?.GetValue(w) as SkinnedMeshRenderer;
                if (!smr || !smr.gameObject.activeInHierarchy || !smr.sharedMesh || !smr.sharedMesh.isReadable) continue;
                var m = smr.sharedMesh;
                var bones = new HashSet<Transform>();
                var bl = smr.bones;
                foreach (var x in m.boneWeights)
                {
                    if (x.weight0 > 0 && x.boneIndex0 < bl.Length && bl[x.boneIndex0]) bones.Add(bl[x.boneIndex0]);
                    if (x.weight1 > 0 && x.boneIndex1 < bl.Length && bl[x.boneIndex1]) bones.Add(bl[x.boneIndex1]);
                    if (x.weight2 > 0 && x.boneIndex2 < bl.Length && bl[x.boneIndex2]) bones.Add(bl[x.boneIndex2]);
                    if (x.weight3 > 0 && x.boneIndex3 < bl.Length && bl[x.boneIndex3]) bones.Add(bl[x.boneIndex3]);
                }
                l.Add(new MxGarment { Part = p.Part, Name = w.Renderer, Smr = smr, Bones = bones, T = m.triangles });
            }
        }
        return l;
    }

    /// <summary>A renderer's vertices skinned on the CPU from its bones now (linear blend; the mesh's own bind poses).</summary>
    static Vector3[] MxSkin(SkinnedMeshRenderer r)
    {
        var m = r.sharedMesh;
        var v = m.vertices; var bw = m.boneWeights; var bp = m.bindposes; var b = r.bones;
        var mats = new Matrix4x4[bp.Length];
        for (int i = 0; i < bp.Length; i++) mats[i] = i < b.Length && b[i] ? b[i].localToWorldMatrix * bp[i] : Matrix4x4.zero;
        var res = new Vector3[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var w = bw[i];
            Vector3 p = w.weight0 * mats[w.boneIndex0].MultiplyPoint3x4(v[i]);
            if (w.weight1 > 0) p += w.weight1 * mats[w.boneIndex1].MultiplyPoint3x4(v[i]);
            if (w.weight2 > 0) p += w.weight2 * mats[w.boneIndex2].MultiplyPoint3x4(v[i]);
            if (w.weight3 > 0) p += w.weight3 * mats[w.boneIndex3].MultiplyPoint3x4(v[i]);
            res[i] = p;
        }
        return res;
    }

    static void MxSkinAll(List<MxGarment> garments)
    {
        foreach (var g in garments)
        {
            g.V = MxSkin(g.Smr);
            var b = new Bounds(g.V.Length > 0 ? g.V[0] : Vector3.zero, Vector3.zero);
            foreach (var v in g.V) b.Encapsulate(v);
            b.Expand(0.5f);
            g.B = b;
        }
    }

    static Vector3 MxClosestOnTri(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        // Ericson, Real-Time Collision Detection, 5.1.5
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return a;
        Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return b;
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
        Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return c;
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
        float den = 1f / (va + vb + vc);
        return a + ab * (vb * den) + ac * (vc * den);
    }

    /// <summary>Inside a garment (spec 4.2): the nearest point q of its skinned triangles within 0.2 units lies outside the body (d(q) &gt;= -0.0125), and the
    /// point lies on the body's side of q's triangle (its normal oriented by the field's gradient at q) mostly along the normal (-(x - q).n &gt;= 0.6 |x - q|).</summary>
    static bool MxInsideGarment(MxGarment g, Vector3 x, BodyField f)
    {
        if (!g.B.Contains(x)) return false;
        float best = float.MaxValue; int bt = -1; Vector3 bq = default;
        var V = g.V; var T = g.T;
        for (int t = 0; t < T.Length; t += 3)
        {
            Vector3 a = V[T[t]], b = V[T[t + 1]], c = V[T[t + 2]];
            const float r = 0.25f;
            if (x.x < Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - r || x.x > Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + r) continue;
            if (x.y < Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - r || x.y > Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + r) continue;
            if (x.z < Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - r || x.z > Mathf.Max(a.z, Mathf.Max(b.z, c.z)) + r) continue;
            var q = MxClosestOnTri(x, a, b, c);
            float d = (q - x).sqrMagnitude;
            if (d < best) { best = d; bt = t; bq = q; }
        }
        if (bt < 0 || best > 0.04f) return false;
        Vector3 n = Vector3.Cross(V[T[bt + 1]] - V[T[bt]], V[T[bt + 2]] - V[T[bt]]);
        if (n.sqrMagnitude < 1e-16f) return false;
        n.Normalize();
        if (!f.Sample(bq, out float dq, out float3 grad) || dq < -MxBodyTol) return false;
        Vector3 gr = grad;
        if (gr.sqrMagnitude < 1e-12f) return false;
        if (Vector3.Dot(n, gr) < 0) n = -n;
        Vector3 xq = x - bq;
        float s = Vector3.Dot(xq, n);
        float len = xq.magnitude;
        return s < 0f && len > 1e-6f && -s >= 0.6f * len;
    }

    /// <summary>One point against the moment's field and garments: inside the body, under the skin, inside the clothes (only when not inside the body; a
    /// garment weighted to a bone of the point's own chain wraps it and is never counted).</summary>
    static (bool body, bool skin, bool clothes) MxClassify(MxPt p, BodyField f, List<MxGarment> garments)
    {
        bool ok = f.Sample(p.X, out float d, out _);
        bool body = ok && d < -MxBodyTol, skin = ok && d < 0f, cl = false;
        if (!body)
            foreach (var g in garments)
            {
                if (p.Bones != null && g.Bones.Overlaps(p.Bones)) continue;
                if (MxInsideGarment(g, p.X, f)) { cl = true; break; }
            }
        return (body, skin, cl);
    }

    // ------------------------------------------------------------ the points

    static HashSet<Transform> MxBonesOf(DynamicBoneChain c)
    {
        var s = new HashSet<Transform>();
        for (int i = 0; i < c.ParticleCount; i++) { var t = c.ParticleTransform(i); if (t) s.Add(t); }
        return s;
    }

    /// <summary>The HS2 chains (stage 800) that run now: their particles (not the roots) and segment midpoints, as the stage left them.</summary>
    static List<MxPt> MxPointsHs2(Host h, string k)
    {
        var l = new List<MxPt>();
        var db = Db(h, k);
        if (db == null) return l;
        foreach (var c in db.Chains)
        {
            if (!c.Active) continue;
            var bones = MxBonesOf(c);
            string cat = c.Category.ToString();
            for (int i = 1; i < c.ParticleCount; i++)
            {
                int p = c.Parent(i);
                if (p < 0) continue;
                l.Add(new MxPt { X = c.Position(i), Cat = cat, Bones = bones });
                l.Add(new MxPt { X = 0.5f * (c.Position(i) + c.Position(p)), Cat = cat, Mid = true, Bones = bones });
            }
        }
        return l;
    }

    /// <summary>Every chain instance under hair physics: its particles (not the roots) and segment midpoints, as the port reads them (XOut); the chain's
    /// category and bones are those of the HS2 chain the particle was built from (the same as the HS2 pass reads).</summary>
    static List<MxPt> MxPointsNew(Host h, string k, out int simulated, out int inside)
    {
        var l = new List<MxPt>();
        simulated = inside = 0;
        var cs = Chara(h, k);
        if (cs == null) return l;
        foreach (var ch in cs.Chains)
        {
            if (!ch.Active || ch.State == null) continue;
            var bones = new Dictionary<int, HashSet<Transform>>();
            var x = ch.State.XOut;
            for (int i = 0; i < ch.State.Count; i++)
            {
                int p = ch.ParentOf(i);
                if (p < 0) continue;
                int ci = ch.ChainOf(i);
                var c = ch.Chains[ci];
                if (!bones.TryGetValue(ci, out var bs)) bones[ci] = bs = MxBonesOf(c);
                string cat = c.Category.ToString();
                l.Add(new MxPt { X = x[i], Cat = cat, Bones = bs });
                l.Add(new MxPt { X = 0.5f * (Vector3)(x[i] + x[p]), Cat = cat, Mid = true, Bones = bs });
                simulated++;
                if ((ch.State.ChainFlags[i] & ChainState.FlagInsideGarment) != 0) inside++;
            }
        }
        return l;
    }

    static int MxActiveHs2(Host h, string k) => Db(h, k)?.Chains.Count(c => c.Active) ?? 0;

    // ------------------------------------------------------------ the run

    sealed class MxFixture { public string Name; public Func<Host, string> Build; }

    public static void RunMetric()
    {
        Begin();
        var sw = Stopwatch.StartNew();
        var head = new StringBuilder();
        var makeScene = RagdollWorld.MakeScene;
        var freeScene = RagdollWorld.FreeScene;
        RagdollWorld.MakeScene = () => EditorSceneManager.NewPreviewScene();
        RagdollWorld.FreeScene = s => EditorSceneManager.ClosePreviewScene(s);
        var hs2 = new Dictionary<string, MxRun>(StringComparer.Ordinal);
        var neu = new Dictionary<string, MxRun>(StringComparer.Ordinal);
        try
        {
            services = SceneRuntimeTest.NewServices(head);
            LoadTargets();
            rep.AppendLine($"ChainTest.metric (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}); {Load()}");
            rep.AppendLine($"Burst: BurstCompiler.IsEnabled {Unity.Burst.BurstCompiler.IsEnabled}, the kernel's probe job managed flag {ClothBurst.ProbeManaged()}");
            rep.Append(head);
            Info("the metric's code path (spec 4.2, the lead's ruling 3): the posed body field baked at every moment (BodyField.Bake of the cloth state's body and head " +
                 $"at voxel {F(MxVoxel, 3)}), the worn garments skinned on the CPU from their bones; no call of SkinnedField, GarmentSurface or ChainSurfaces");
            var fixtures = new[]
            {
                new MxFixture { Name = "BR-Chan", Build = BrChan }, new MxFixture { Name = "HERO107", Build = Hero }, new MxFixture { Name = "chain-rich", Build = ChainRich },
            };
            mxHashes = new StringBuilder();
            var onlyFx = Arg("-fixtures");
            foreach (var fx in fixtures)
            {
                if (onlyFx != null && !onlyFx.Split(',').Contains(fx.Name)) continue;
                current = "IX " + fx.Name;
                rep.AppendLine();
                rep.AppendLine($"== IX {fx.Name}");
                var t0 = Stopwatch.StartNew();
                try { MxFixtureRun(fx, out var a, out var b); hs2[fx.Name] = a; neu[fx.Name] = b; }
                catch (Exception e) { Check($"IX {fx.Name}: the run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
                Info($"({t0.Elapsed.TotalSeconds:F1} s)");
            }
            MxJudge(hs2, neu);
            string hp = (Arg("-report") ?? Path.Combine(OutDir, "chain_metric_report.txt")) + ".hashes.tsv";
            File.WriteAllText(hp, mxHashes.ToString(), new UTF8Encoding(false));
            // a hash per pass over its moments' lines (the deterministic host's line: three processes print the same values)
            foreach (var grp in mxHashes.ToString().Split('\n').Where(l => l.Length > 0).Select(l => l.Split('\t')).GroupBy(a => a[0] + " " + a[1]))
                Measure($"IXh {grp.Key}: {grp.Count()} moment-part lines, pass hash {MxHashText(string.Join("|", grp.Select(a => string.Join(",", a))))} (per-moment lines in {Path.GetFileName(hp)})");
        }
        catch (Exception e) { current = "run"; Check("run (exception)", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        RagdollWorld.MakeScene = makeScene;
        RagdollWorld.FreeScene = freeScene;
        End(Arg("-report") ?? Path.Combine(OutDir, "chain_metric_report.txt"), sw, "ChainTest.RunMetric (headless)");
        HS2Next.Motion.Face.FaceSetup.Seed = null;
        services?.Catalog?.UnloadAll();
        Debug.Log($"CHAIN METRIC DONE: {passes} PASS, {fails} FAIL");
        if (fails > 0) TestExit.Exit(1);
    }

    /// <summary>n scene steps of 1/60 s in the paused scene (a field bake running is completed synchronously before a step: the product's rule).</summary>
    static void MxStep(Host h, int n) => h.Ok(new { cmd = "scene.step", n, dt = Dt }, "scene.step " + n);

    // per moment and part, the SHA-256 of the points' float bits (the deterministic host's proof: three processes compared line by line)
    static StringBuilder mxHashes;
    static readonly System.Security.Cryptography.SHA256 MxSha = System.Security.Cryptography.SHA256.Create();

    static string MxHashText(string text) => BitConverter.ToString(MxSha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").Substring(0, 16);

    static string MxHashOf(IEnumerable<Vector3> pts)
    {
        var ms = new MemoryStream();
        foreach (var p in pts) { ms.Write(BitConverter.GetBytes(p.x), 0, 4); ms.Write(BitConverter.GetBytes(p.y), 0, 4); ms.Write(BitConverter.GetBytes(p.z), 0, 4); }
        ms.Position = 0;
        return BitConverter.ToString(MxSha.ComputeHash(ms)).Replace("-", "").Substring(0, 16);
    }

    /// <summary>(The lead's ruling of 2026-11-17 23:3x) Before a warm-up: by real time (capped 120 s) until the skinned body is the field with no bake running and
    /// the garments' surfaces are built, so no frame of the moments collides with the fitted shapes; the wait printed.</summary>
    static void MxWaitReady(Host h, ClothChara cs, string what)
    {
        // a readiness read only (the instances' own counts, as hair.status reads them); the metric itself never reads the solver's surfaces or field
        bool Ready() => cs != null && cs.ChainBody == "field" && !cs.ChainFieldBaking && (!cs.Chains.Any(c => c.Active && c.Values.CollideClothes) || cs.Chains.Any(c => c.Active && c.Garments > 0));
        var sw = Stopwatch.StartNew();
        int frames = 0;
        while (!Ready() && sw.Elapsed.TotalSeconds < 120) { h.Frames(1); frames++; System.Threading.Thread.Sleep(1); }
        Info($"{what}: ready before the warm-up {Ready()} after {F(sw.Elapsed.TotalSeconds, 2)} s ({frames} frames; body {cs?.ChainBody}, baking {cs?.ChainFieldBaking}, garments met {(cs == null ? 0 : cs.Chains.Where(c => c.Active).Select(c => c.Garments).DefaultIfEmpty(0).Max())})");
    }

    static void MxWaitBody(Host h, ClothChara cs, double seconds = 120)
    {
        var sw = Stopwatch.StartNew();
        while (cs != null && (cs.ChainBody != "field" || cs.ChainFieldBaking) && sw.Elapsed.TotalSeconds < seconds) { h.Frames(1); System.Threading.Thread.Sleep(1); }
    }

    static void MxFixtureRun(MxFixture fx, out MxRun hs2, out MxRun neu)
    {
        hs2 = new MxRun(); neu = new MxRun();
        var h = NewHost();
        try
        {
            // the deterministic host (ZQ17's repeatability, the lead's ruling of 2026-11-17 23:5x): the scene paused from the start, so pumped frames step
            // nothing; every frame of the passes is a scene.step of 1/60 s (the animation, the substeps and the field bakes fixed per frame)
            h.Ok(new { cmd = "scene.pause", paused = true }, fx.Name + ": scene.pause");
            string k = fx.Build(h);
            h.Ok(new { cmd = "chara.motion", key = k, look = false }, fx.Name + ": look off");
            h.Frames(10);
            var parts = ChainParts(h, k);
            Info($"{fx.Name}: parts with chains {string.Join(", ", parts)}; HS2 chains active {MxActiveHs2(h, k)}");
            // the cloth state (the posed field's inputs: the body and head renderers), as Step 0
            var run = h.Part.Bake(k, MxVoxel);
            var swb = Stopwatch.StartNew();
            while (run != null && !run.Done && swb.ElapsedMilliseconds < 120000) { h.Frames(1); System.Threading.Thread.Sleep(1); }
            var cs = Chara(h, k);
            if (cs == null) { Check($"IX {fx.Name}: the cloth state", false, "none after cloth.bake"); return; }
            var garments = MxGarments(h, k);
            Info($"{fx.Name}: garments {string.Join(", ", garments.Select(g => g.Part + "/" + g.Name + " (" + g.T.Length / 3 + " tris, bones " + g.Bones.Count + ")"))}");
            var bodyR = (List<SkinnedMeshRenderer>)MxBodyRenderersM.Invoke(cs, null);
            Info($"{fx.Name}: body renderers {string.Join(", ", bodyR.Select(x => x.name + " " + x.sharedMesh.vertexCount))}");

            MxPass(h, k, fx.Name, "HS2", hs2, garments, cs, () => MxPointsHs2(h, k), null);

            // every chain part under hair physics (one call, the product's way), the skinned body baked by real time before the moments
            var r = h.Ok(new { cmd = "hair.use", key = k, parts = parts.ToArray(), on = true }, fx.Name + ": hair.use every chain part");
            h.Rt.ApplyNow();
            cs = Chara(h, k);
            // the deterministic host (the lead's ruling of 2026-11-18 03:5x): one scene.step of 1/60 instead of a real-time pump of frames; a scene.step completes
            // a running skinned-field bake synchronously before it steps (the product's rule), so the passes start from the same state in every process
            MxStep(h, 1);
            Info($"{fx.Name}: after hair.use and one scene.step: body {cs?.ChainBody}, baking {cs?.ChainFieldBaking}");
            var st = h.Ok(new { cmd = "hair.status", key = k }, fx.Name + ": hair.status");
            var rows = (JArray)st["rows"] ?? new JArray();
            Info($"{fx.Name}: hair.use chains {r.Value<int?>("chains")}, particles {r.Value<int?>("particles")}; hair.status " +
                 string.Join("; ", rows.Select(x => $"{x.Value<string>("part")} {x.Value<int?>("particles")} particles active {x.Value<bool?>("active")} body {x.Value<string>("body")} garments {x.Value<int?>("garments")}")) +
                 $"; HS2 chains active now {MxActiveHs2(h, k)}");
            MxPass(h, k, fx.Name, "hair physics", neu, garments, cs, null, () => { var l = MxPointsNew(h, k, out int s, out int ins); return (l, s, ins); });
        }
        finally { h.Dispose(); }
    }

    /// <summary>One chain kind over the three animations and the two still poses; the IX1 controls on the first moment of each pass.</summary>
    static void MxPass(Host h, string k, string fx, string kind, MxRun run, List<MxGarment> garments, ClothChara cs, Func<List<MxPt>> hs2Points,
        Func<(List<MxPt> pts, int simulated, int inside)> newPoints)
    {
        bool controls = false, movedDone = false;
        run.Offsets ??= MxOffsets.Select(_ => new MxRun()).ToArray();
        void Moment(string cell, bool anim, int oi)
        {
            List<MxPt> pts, xout = null, simX = null;
            if (hs2Points != null) pts = hs2Points();
            else
            {
                var x = newPoints(); run.Simulated += x.simulated; run.InsideGarment += x.inside;
                // the judged set: the bones as drawn after the port (spec 4.2's drawn chain, what the user sees; the lead's ruling of 2026-11-17 23:3x);
                // IXd (printed, not judged): the kernel's output copy XOut and the simulated X at the same moment
                pts = MxPointsOf(h, k, 1, run.Gaps);
                run.DiagXOut ??= new MxRun(); run.DiagX ??= new MxRun();
                xout = x.pts;
                simX = MxPointsOf(h, k, 2, null);
            }
            if (mxHashes != null)
            {
                string t = h.Rt.Clock.Time.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                foreach (var g in pts.GroupBy(p => p.Cat).OrderBy(g => g.Key, StringComparer.Ordinal))
                    mxHashes.Append($"{fx}\t{kind}\t{cell}@{MxOff(oi)}\t{run.Moments}\t{t}\t{g.Key}\t{MxHashOf(g.Select(p => p.X))}\n");
                if (xout != null) mxHashes.Append($"{fx}\t{kind} XOut\t{cell}@{MxOff(oi)}\t{run.Moments}\t{t}\tall\t{MxHashOf(xout.Select(p => p.X))}\n");
            }
            var f = MxBake(cs);
            run.Moments++;
            if (f == null) { Check($"IX1 {fx} {kind} {cell}: the posed field", false, "no field baked"); return; }
            run.Bakes++;
            try
            {
                MxSkinAll(garments);
                var ct = run.Cell(cell);
                var o = run.Offsets[oi];
                var oc = o.Cell(cell);
                o.Moments++;
                foreach (var p in pts)
                {
                    var (body, skin, cl) = MxClassify(p, f, garments);
                    ct.Add(body, skin, cl);
                    run.Cat(p.Cat).Add(body, skin, cl);
                    run.All.Add(body, skin, cl);
                    if (anim) run.Anim.Add(body, skin, cl);
                    oc.Add(body, skin, cl);
                    o.Cat(p.Cat).Add(body, skin, cl);
                    o.All.Add(body, skin, cl);
                    if (anim) o.Anim.Add(body, skin, cl);
                }
                if (!controls) { controls = true; MxControls(fx, kind, cs, f, garments, pts); }
                if (newPoints != null && !movedDone) movedDone = MxMovedControl(fx, cell, run.Moments, f, garments, pts);
                foreach (var (dr, set) in new[] { (run.DiagXOut, xout), (run.DiagX, simX) })
                {
                    if (dr == null || set == null) continue;
                    var dc = dr.Cell(cell);
                    foreach (var p in set)
                    {
                        var (body, skin, cl) = MxClassify(p, f, garments);
                        dc.Add(body, skin, cl);
                        dr.Cat(p.Cat).Add(body, skin, cl);
                        dr.All.Add(body, skin, cl);
                        if (anim) dr.Anim.Add(body, skin, cl);
                    }
                }
            }
            finally { f.Dispose(); }
        }
        foreach (var an in MxAnims)
        {
            for (int oi = 0; oi < MxOffsets.Length; oi++)
            {
                if (newPoints != null) MxWaitReady(h, cs, $"{fx} {kind} {an.name} from {MxOff(oi)} s");
                h.Ok(new { cmd = "chara.anime", key = k, group = an.g, category = an.c, no = an.n, time = MxOffsets[oi], speed = 1f }, $"{fx} {kind}: {an.name} from {MxOff(oi)} s");
                MxStep(h, MxWarm);
                for (int s = 0; s < MxMoments; s++) { MxStep(h, MxApart); Moment(an.name, true, oi); }
                Info($"{fx} {kind} {an.name} from {MxOff(oi)} s: {run.Offsets[oi].Cell(an.name).Text()}");
            }
            Info($"{fx} {kind} {an.name} (the five offsets' counts together): {run.Cell(an.name).Text()}");
        }
        foreach (var an in MxStills)
        {
            for (int oi = 0; oi < MxOffsets.Length; oi++)
            {
                if (newPoints != null) MxWaitReady(h, cs, $"{fx} {kind} {an.name} at {MxOff(oi)} s more");
                h.Ok(new { cmd = "chara.anime", key = k, group = an.g, category = an.c, no = an.n, time = 0.5f + MxOffsets[oi], speed = 0f }, $"{fx} {kind}: {an.name} at 0.5 + {MxOff(oi)} s");
                MxStep(h, MxStillFrames);
                Moment(an.name, false, oi);
                Info($"{fx} {kind} {an.name} at 0.5 + {MxOff(oi)} s: {run.Offsets[oi].Cell(an.name).Text()}");
            }
        }
        Info($"{fx} {kind} the three animations: {run.Anim.Text()}");
        Info($"{fx} {kind} the whole set: {run.All.Text()}; per category: " + string.Join("; ", run.Cats.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => c.Key + " " + c.Value.Text())));
        if (newPoints != null && !movedDone) Check($"IX1 {fx}: a chain particle moved 0.05 inside the body", false, "no particle within 0.25 of the body at any of the pass's moments");
        Info($"{fx} {kind}: moments {run.Moments}, posed field bakes {run.Bakes} at voxel {F(MxVoxel, 3)}; scene time at the end {h.Rt.Clock.Time.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}");
        Check($"IX1 {fx} {kind}: the metric's field is the posed bake of each moment ({run.Bakes} bakes at voxel {F(MxVoxel, 3)} for {run.Moments} moments; the solver's skinned field is not read)",
              run.Bakes == run.Moments && run.Moments == MxOffsets.Length * (MxAnims.Length * MxMoments + MxStills.Length));
    }

    /// <summary>IX1's controls in the moment's own field and garments: a point 0.05 inside the chest; points halfway under the largest garment; on the hair
    /// physics pass a chain particle moved 0.05 inside the body and a point placed under the top.</summary>
    static void MxControls(string fx, string kind, ClothChara cs, BodyField f, List<MxGarment> garments, List<MxPt> pts)
    {
        var bodyR = (List<SkinnedMeshRenderer>)MxBodyRenderersM.Invoke(cs, null);
        if (kind == "HS2")
        {
            var sv = MxSkin(bodyR[0]);
            int ci = -1; float bestY = float.MinValue;
            for (int i = 0; i < sv.Length; i += 7)
                if (f.Sample(sv[i], out float d1, out float3 g1) && Mathf.Abs(d1) < 0.01f && ((Vector3)g1).z > 0.7f && sv[i].y > bestY) { bestY = sv[i].y; ci = i; }
            float dIn = float.NaN;
            if (ci >= 0)
            {
                f.Sample(sv[ci], out _, out float3 gc);
                var inside = new MxPt { X = sv[ci] - ((Vector3)gc).normalized * 0.05f };
                f.Sample(inside.X, out dIn, out _);
                Check($"IX1 {fx}: a point 0.05 inside the front of the chest (y {F(sv[ci].y, 2)}) reads d {F(dIn)} and is counted inside the body", MxClassify(inside, f, garments).body);
            }
            else Check($"IX1 {fx}: a point 0.05 inside the front of the chest", false, "no front surface vertex found");
            if (garments.Count == 0) { Check($"IX1 {fx}: points halfway under a garment", false, "no garment"); return; }
            var gg = garments.OrderByDescending(x => x.T.Length).First();
            int hits = 0, tried = 0;
            for (int i = 0; i < gg.V.Length && tried < 200; i += 11)
            {
                if (!f.Sample(gg.V[i], out float dv, out float3 gv) || dv < 0.03f) continue;
                tried++;
                var under = new MxPt { X = gg.V[i] - ((Vector3)gv).normalized * (0.5f * dv) };
                if (MxClassify(under, f, new List<MxGarment> { gg }).clothes) hits++;
            }
            Check($"IX1 {fx}: of {tried} points halfway between a vertex of {gg.Name} (>= 0.03 off the body) and the body, {hits} counted inside it ({(tried == 0 ? "-" : F(100.0 * hits / tried, 1))} %, bar >= 70 %; Step 0: 154 boots, 163 shoes of 200)",
                  tried >= 100 && hits >= 0.7 * tried);
            return;
        }
        // (the hair physics pass's 'a chain particle moved 0.05 inside the body' is MxMovedControl, tried at every moment until one is near)
        // a point placed under the top, for a hair chain (not the top's own bones)
        var top = garments.Where(x => x.Part == "clothes:top").OrderByDescending(x => x.T.Length).FirstOrDefault();
        var hair = pts.FirstOrDefault(p => p.Cat == DynamicBoneCategory.Hair.ToString());
        if (top == null || hair.Bones == null) { Check($"IX1 {fx}: a point placed under the top", false, top == null ? "no top" : "no hair chain point"); return; }
        int tried2 = 0; bool counted = false; string at = "";
        for (int i = 0; i < top.V.Length && !counted && tried2 < 400; i += 11)
        {
            if (!f.Sample(top.V[i], out float dv, out float3 gv) || dv < 0.03f) continue;
            tried2++;
            var under = new MxPt { X = top.V[i] - ((Vector3)gv).normalized * (0.5f * dv), Cat = hair.Cat, Bones = hair.Bones };
            var c = MxClassify(under, f, garments);
            if (c.clothes && !c.body) { counted = true; at = $"vertex {i}, {F(dv)} off the body"; }
        }
        Check($"IX1 {fx}: a point placed under the top ({top.Name}) for a hair chain is counted inside the clothes ({(counted ? at : "none of " + tried2 + " tried")})", counted);
    }

    /// <summary>IX1(c) at one moment of the hair physics pass: a chain particle within 0.25 of the body moved 0.05 inside it is counted inside the body; false
    /// when no particle of this moment is that near (the pass tries its moments in order, the lead's ruling of 2026-11-18 03:4x).</summary>
    static bool MxMovedControl(string fx, string cell, int moment, BodyField f, List<MxGarment> garments, List<MxPt> pts)
    {
        foreach (var p in pts)
        {
            if (p.Mid || !f.Sample(p.X, out float d, out float3 g) || Mathf.Abs(d) > 0.25f || ((Vector3)g).sqrMagnitude < 0.25f) continue;
            var q = new MxPt { X = p.X - ((Vector3)g).normalized * (d + 0.05f), Cat = p.Cat, Bones = p.Bones };
            f.Sample(q.X, out float dq, out _);
            Check($"IX1 {fx}: a chain particle ({p.Cat}, d {F(d)}; {cell}, moment {moment}) moved 0.05 inside the body reads d {F(dq)} and is counted inside the body",
                  MxClassify(q, f, garments).body);
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------ IX2-IX7, IA1

    /// <summary>The mean over the start offsets of a tally's share (the judged value; the lead's ruling of 2026-11-18 06:4x).</summary>
    static double MxMean(MxRun r, Func<MxRun, MxTally> sel) => r?.Offsets == null ? 0 : r.Offsets.Average(o => sel(o).Share);

    /// <summary>Every offset's share and the spread (max - min) of a tally, for the print beside a judged line.</summary>
    static string MxSpread(MxRun r, Func<MxRun, MxTally> sel)
    {
        if (r?.Offsets == null) return "-";
        var v = r.Offsets.Select(o => sel(o).Share).ToList();
        return $"[{string.Join(", ", v.Select(x => F(x, 2)))}] spread {F(v.Max() - v.Min(), 2)}";
    }

    /// <summary>A category's tally summed over the fixtures, per offset (a pseudo-run whose offsets are the sums) for the means of IX4's categories and IA1.</summary>
    static MxRun MxSum(IEnumerable<MxRun> runs)
    {
        var s = new MxRun { Offsets = MxOffsets.Select(_ => new MxRun()).ToArray() };
        foreach (var r in runs.Where(x => x?.Offsets != null))
            for (int i = 0; i < MxOffsets.Length; i++)
            {
                s.Offsets[i].All.Add(r.Offsets[i].All);
                foreach (var kv in r.Offsets[i].Cats) s.Offsets[i].Cat(kv.Key).Add(kv.Value);
            }
        return s;
    }

    static void MxJudge(Dictionary<string, MxRun> hs2, Dictionary<string, MxRun> neu)
    {
        current = "IX2";
        rep.AppendLine();
        rep.AppendLine("== IX2 the HS2 chains against Step 0's baseline (S0-2), the three animations, per fixture (within +-1 percentage point)");
        foreach (var (fx, b) in MxBaseline)
        {
            if (!hs2.TryGetValue(fx, out var r)) { Check($"IX2 {fx}", false, "the fixture did not run"); continue; }
            double o0 = r.Offsets?[0].Anim.Share ?? r.Anim.Share;
            Check($"IX2 {fx}: the HS2 chains' either share from the start offset 0 (Step 0's form) {F(o0, 2)} % against Step 0's {F(b, 2)} % ({r.Offsets?[0].Anim.Text()}; " +
                  $"the five offsets {MxSpread(r, x => x.Anim)}, their mean {F(MxMean(r, x => x.Anim), 2)} %)", Math.Abs(o0 - b) <= 1.0 + 1e-9);
        }

        current = "IX4";
        rep.AppendLine();
        rep.AppendLine("== IX4 per category and per (fixture, animation) cell: hair physics not above the HS2 chains' + 0.5 percentage points (the means over the five " +
                       "start offsets 0, 0.2, 0.4, 0.6, 0.8 s, the lead's ruling of 2026-11-18 06:4x; every offset's value and the spread printed)");
        var catH = new Dictionary<string, MxTally>(StringComparer.Ordinal);
        var catN = new Dictionary<string, MxTally>(StringComparer.Ordinal);
        var allH = new MxTally(); var allN = new MxTally();
        bool cellsOk = true, catsOk = true;
        foreach (var fx in MxBaseline.Select(x => x.fixture))
        {
            if (!hs2.TryGetValue(fx, out var a) || !neu.TryGetValue(fx, out var b)) continue;
            allH.Add(a.All); allN.Add(b.All);
            foreach (var kv in a.Cats) { if (!catH.TryGetValue(kv.Key, out var t)) catH[kv.Key] = t = new MxTally(); t.Add(kv.Value); }
            foreach (var kv in b.Cats) { if (!catN.TryGetValue(kv.Key, out var t)) catN[kv.Key] = t = new MxTally(); t.Add(kv.Value); }
        }
        // judged categories: hair and the skirt chains (the clothes' chains), spec 19.2 IX4; accessories printed. The means over the offsets of the
        // category summed over the fixtures
        var sumH = MxSum(MxBaseline.Select(x => hs2.TryGetValue(x.fixture, out var r) ? r : null));
        var sumN = MxSum(MxBaseline.Select(x => neu.TryGetValue(x.fixture, out var r) ? r : null));
        foreach (var (cat, label) in new[] { ("Hair", "hair"), ("Clothes", "skirt chains") })
        {
            catH.TryGetValue(cat, out var a); catN.TryGetValue(cat, out var b);
            a = a ?? new MxTally(); b = b ?? new MxTally();
            double ma = MxMean(sumH, x => x.Cat(cat)), mb = MxMean(sumN, x => x.Cat(cat));
            bool ok = b.Points > 0 && mb <= ma + MxCellSlack + 1e-9;
            catsOk &= ok;
            Check($"IX4 category {label}: hair physics {F(mb, 2)} % against the HS2 chains' {F(ma, 2)} % (the means over the offsets; HS2 {MxSpread(sumH, x => x.Cat(cat))}, " +
                  $"hair physics {MxSpread(sumN, x => x.Cat(cat))}; the five offsets' counts: HS2 {a.Text()}; hair physics {b.Text()})", ok);
        }
        foreach (var kv in catN.Where(c => c.Key != "Hair" && c.Key != "Clothes").OrderBy(c => c.Key, StringComparer.Ordinal))
        {
            catH.TryGetValue(kv.Key, out var a);
            Info($"IX4 category {kv.Key} (printed, not judged): hair physics {F(kv.Value.Share, 2)} % against the HS2 chains' {F(a?.Share ?? 0, 2)} % (HS2 {a?.Text() ?? "-"}; hair physics {kv.Value.Text()})");
        }
        foreach (var fx in MxBaseline.Select(x => x.fixture))
        {
            if (!hs2.TryGetValue(fx, out var a) || !neu.TryGetValue(fx, out var b)) { Check($"IX4 {fx}", false, "the fixture did not run"); cellsOk = false; continue; }
            foreach (var an in MxAnims)
            {
                var x = a.Cell(an.name); var y = b.Cell(an.name);
                double mx = MxMean(a, r => r.Cell(an.name)), my = MxMean(b, r => r.Cell(an.name));
                bool ok = y.Points > 0 && my <= mx + MxCellSlack + 1e-9;
                cellsOk &= ok;
                Check($"IX4 {fx} {an.name}: hair physics {F(my, 2)} % against the HS2 chains' {F(mx, 2)} % (the means over the offsets; HS2 {MxSpread(a, r => r.Cell(an.name))}, " +
                      $"hair physics {MxSpread(b, r => r.Cell(an.name))}; the five offsets' counts: HS2 {x.Text()}; hair physics {y.Text()})", ok);
            }
        }

        current = "IX5";
        rep.AppendLine();
        rep.AppendLine("== IX5 the still poses (Idle_00 and Chair_A at time 0.5 + the offset, speed 0, after 120 frames): not above the HS2 chains' + 0.5 percentage points " +
                       "(the means over the five offsets)");
        foreach (var fx in MxBaseline.Select(x => x.fixture))
        {
            if (!hs2.TryGetValue(fx, out var a) || !neu.TryGetValue(fx, out var b)) { Check($"IX5 {fx}", false, "the fixture did not run"); cellsOk = false; continue; }
            foreach (var an in MxStills)
            {
                var x = a.Cell(an.name); var y = b.Cell(an.name);
                double mx = MxMean(a, r => r.Cell(an.name)), my = MxMean(b, r => r.Cell(an.name));
                bool ok = y.Points > 0 && my <= mx + MxCellSlack + 1e-9;
                cellsOk &= ok;
                Check($"IX5 {fx} {an.name}: hair physics {F(my, 2)} % against the HS2 chains' {F(mx, 2)} % (the means over the offsets; HS2 {MxSpread(a, r => r.Cell(an.name))}, " +
                      $"hair physics {MxSpread(b, r => r.Cell(an.name))}; the five offsets' counts: HS2 {x.Text()}; hair physics {y.Text()})", ok);
            }
        }

        current = "IX6";
        rep.AppendLine();
        rep.AppendLine("== IX6 7.1's minimal chain on the same set (reported)");
        Info("IX6 reported, the chain is gone (ZQ96): 7.1's minimal chain was replaced by hair physics (ZQ96 (a)) and no code of it is left to run, so its numbers are " +
             "Step 0's S0-2 record over the three animations (the reason for 7.4; the lead's ruling of 19:2x): " + string.Join("; ", MxMinimal7_1.Select(x => x.fixture + " " + x.text)));

        current = "IX7";
        rep.AppendLine();
        rep.AppendLine("== IX7 chain points left inside a garment at the moments (insideGarment; reported, the lead reads it)");
        foreach (var fx in MxBaseline.Select(x => x.fixture))
        {
            if (!neu.TryGetValue(fx, out var b)) continue;
            Measure($"IX7 {fx}: {b.InsideGarment} of {b.Simulated} simulated particles at the {b.Moments} moments left inside a garment ({(b.Simulated == 0 ? "-" : F(100.0 * b.InsideGarment / b.Simulated, 2))} %)");
        }

        current = "IXd";
        rep.AppendLine();
        rep.AppendLine("== IXd (diagnostic, printed, not judged; the lead's 23:2x) hair physics on three point sets at the same moments: (a) the bones as drawn after the port " +
                       "(what IX3-IX5 / IA1 judge, the lead's ruling of 23:3x), (b) the kernel's output copy XOut, (c) the simulated X; and |drawn - XOut| per particle");
        string Row(MxTally t) => $"{F(t.Share, 2)} % (body {(t.Points == 0 ? "-" : F(100.0 * t.Body / t.Points, 2))}, clothes {(t.Points == 0 ? "-" : F(100.0 * t.Clothes / t.Points, 2))}, n {t.Points})";
        foreach (var fx in MxBaseline.Select(x => x.fixture))
        {
            if (!neu.TryGetValue(fx, out var b) || b.DiagXOut == null || b.DiagX == null) continue;
            hs2.TryGetValue(fx, out var a);
            var cells = MxAnims.Select(x => x.name).Concat(MxStills.Select(x => x.name)).ToList();
            foreach (var c in cells)
                Info($"IXd {fx} {c}: HS2 {(a == null ? "-" : Row(a.Cell(c)))} | (a) drawn {Row(b.Cell(c))} | (b) XOut {Row(b.DiagXOut.Cell(c))} | (c) X {Row(b.DiagX.Cell(c))}");
            foreach (var cat in b.Cats.Keys.OrderBy(x => x, StringComparer.Ordinal))
                Info($"IXd {fx} category {cat}: HS2 {(a == null || !a.Cats.ContainsKey(cat) ? "-" : Row(a.Cat(cat)))} | (a) drawn {Row(b.Cat(cat))} | (b) XOut {Row(b.DiagXOut.Cat(cat))} | (c) X {Row(b.DiagX.Cat(cat))}");
            Measure($"IXd {fx} whole set: HS2 {(a == null ? "-" : Row(a.All))} | (a) drawn {Row(b.All)} | (b) XOut {Row(b.DiagXOut.All)} | (c) X {Row(b.DiagX.All)}");
            foreach (var kv in b.Gaps.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                var g = kv.Value; g.Sort();
                if (g.Count == 0) continue;
                float Q(double q) => g[Math.Min(g.Count - 1, (int)(q * (g.Count - 1) + 0.5))];
                Measure($"IXd {fx} {kv.Key}: |drawn child - XOut particle| over {g.Count} particle-moments: p50 {F(Q(0.5))}, p90 {F(Q(0.9))}, p99 {F(Q(0.99))}, max {F(g[g.Count - 1])}; " +
                        $"over 0.0125: {g.Count(x => x > 0.0125)}, over 0.05: {g.Count(x => x > 0.05)}");
            }
        }

        current = "IA1";
        rep.AppendLine();
        rep.AppendLine("== IA1 (IX3) the acceptance line (spec 19.3): lower over the whole set; no cell and no category above the HS2 chains' by more than 0.5 points; the goal: " +
                       "chain-rich at most half (the means over the five start offsets, the lead's ruling of 2026-11-18 06:4x)");
        int ran = MxBaseline.Count(x => hs2.ContainsKey(x.fixture) && neu.ContainsKey(x.fixture));
        double mAllH = MxMean(sumH, x => x.All), mAllN = MxMean(sumN, x => x.All);
        Check($"IA1 lower: hair physics over the whole set {F(mAllN, 2)} % against the HS2 chains' {F(mAllH, 2)} % (the means over the offsets; HS2 {MxSpread(sumH, x => x.All)}, " +
              $"hair physics {MxSpread(sumN, x => x.All)}; {ran} of 3 fixtures; the five offsets' counts: HS2 {allH.Text()}; hair physics {allN.Text()})",
              ran == 3 && allN.Points > 0 && mAllN < mAllH);
        Check($"IA1 no cell and no category above the HS2 chains' + 0.5 points (IX4's {MxAnims.Length * 3} cells and 2 categories, IX5's {MxStills.Length * 3} cells)", ran == 3 && cellsOk && catsOk);
        if (hs2.TryGetValue("chain-rich", out var rh) && neu.TryGetValue("chain-rich", out var rn))
        {
            double gn = MxMean(rn, x => x.All), gh = MxMean(rh, x => x.All);
            string line = $"IA1 the goal (WARN above): chain-rich hair physics {F(gn, 2)} % against half of the HS2 chains' {F(gh, 2)} % = {F(gh / 2, 2)} % (the means over the offsets; " +
                          $"HS2 {MxSpread(rh, x => x.All)}, hair physics {MxSpread(rn, x => x.All)})";
            if (gn <= gh / 2 + 1e-9) Check(line, true);
            else Warn(line);
        }
        else Warn("IA1 the goal: chain-rich did not run");
        Measure($"IA1 shares (either, the whole set; the means over the offsets): " + string.Join("; ", MxBaseline.Select(x => x.fixture).Where(hs2.ContainsKey).Select(fx =>
            $"{fx} HS2 {F(MxMean(hs2[fx], x => x.All), 2)} % / hair physics {(neu.TryGetValue(fx, out var b) ? F(MxMean(b, x => x.All), 2) : "-")} %")) +
            $"; all HS2 {F(mAllH, 2)} % / hair physics {F(mAllN, 2)} %");
    }
}
