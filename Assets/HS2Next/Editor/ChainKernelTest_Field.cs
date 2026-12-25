// ChainKernelTest.RunField: the skinned field and the garment surface on the targets (8.2, 19.2 IC1, IC2,
// 19.5 IT5-IT8). Fixtures BR-Chan and HERO107 of Tools/targets.json and the chain-rich variant (BR-Chan with the pleated skirt
// illusion.hs2#4 and the back hair "Straight2"), each in Idle_00, dance_00 and Chair_A from time 0 at speed 1: 60 frames of warm-up, then
// a moment every 20 frames, every third of 12 moments read (S0-4's sampling). At a moment: the HS2 chains' points (particles and segment
// midpoints), the posed field of the body and head (7.1's baker, the moment's bones and blend shapes: the truth), and S0-4's probe set:
// every third welded posed vertex within 0.3 units of a chain point, offset along the posed field's gradient by -0.05, -0.025, 0, +0.025,
// +0.05, +0.1 units. Inside = posed d < -0.0125, outside = posed d > +0.0125. The product's collider is the body's and the head's skinned
// fields (baked once per fixture, the smaller distance of the two); IC2's reference is S0-4's nearest-vertex form (the weights of the
// nearest posed raw vertex of the renderer). Headless; numbers only; nothing is viewed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HS2Next.App;
using HS2Next.ClothKernel;
using HS2Next.Content;
using HS2Next.Motion.DynamicBones;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class ChainKernelTest
{
    const float FieldDt = 1f / 60f;
    const float BodyTol = 0.0125f;
    static RuntimeServices fieldServices;
    static readonly List<FieldHost> hosts = new List<FieldHost>();
    static readonly MethodInfo BodyPartsM = typeof(ClothChara).GetMethod("BodyParts", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly MethodInfo BodyRenderersM = typeof(ClothChara).GetMethod("BodyRenderers", BindingFlags.Instance | BindingFlags.NonPublic);

    sealed class FieldHost
    {
        public AppCore App;
        public SceneRuntime Rt => App.Runtime;
        public ClothPart Part => App.Runtime.GetPart<ClothPart>();
        public readonly StringBuilder Failed = new StringBuilder();
        public JObject Ok(object request, string what)
        {
            var r = JObject.Parse(App.Call(JsonConvert.SerializeObject(request)));
            if (r.Value<bool?>("ok") != true) Failed.AppendLine(what + ": " + r.ToString(Formatting.None));
            return r;
        }
        public void Frames(int n) { for (int i = 0; i < n; i++) App.Frame(FieldDt); }
    }

    static Func<UnityEngine.SceneManagement.Scene> savedMake;
    static Action<UnityEngine.SceneManagement.Scene> savedFree;

    static FieldHost NewFieldHost(string name)
    {
        if (fieldServices == null)
        {
            fieldServices = SceneRuntimeTest.NewServices(new StringBuilder());
            savedMake = RagdollWorld.MakeScene; savedFree = RagdollWorld.FreeScene;
            RagdollWorld.MakeScene = () => EditorSceneManager.NewPreviewScene();
            RagdollWorld.FreeScene = sc => EditorSceneManager.ClosePreviewScene(sc);
        }
        HS2Next.Motion.Face.FaceSetup.Seed = 0x5eed;
        var s = AppSettings.Defaults(Array.Empty<string>());
        s.Content = CardResolveTest.Settings;
        string dir = Path.Combine(OutDir, "field_host", name);
        s.UserData = Path.Combine(dir, "userdata");
        s.Bridge.OutputDir = Path.Combine(dir, "bridge");
        var opt = fieldServices.NewSessionOptions();
        opt.Ids = new CountingIdSource(0x74c4a1e0UL);
        var h = new FieldHost { App = AppCore.ForTests(fieldServices, s, null, opt) };
        hosts.Add(h);
        return h;
    }

    static partial void CloseHosts()
    {
        foreach (var h in hosts) { try { h.App?.Dispose(); } catch (Exception e) { Info("host dispose threw " + e.Message); } }
        hosts.Clear();
        if (fieldServices != null)
        {
            RagdollWorld.MakeScene = savedMake; RagdollWorld.FreeScene = savedFree;
            fieldServices.Catalog?.UnloadAll();
            fieldServices = null;
        }
    }

    sealed class FieldFixture { public string Name, Rel, Sex; public (string path, string rf)[] Mods; }

    static string RelOf(string rel)
    {
        foreach (var pre in new[] { "chara/female/", "chara/male/" })
            if (rel != null && rel.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) return rel.Substring(pre.Length);
        return rel;
    }

    static List<FieldFixture> FieldFixtures()
    {
        var t = TestTargets.Load(Arg("-targets"));
        string f = RelOf(t.visual.female), m = RelOf(t.visual.male);
        var l = new List<FieldFixture>
        {
            new FieldFixture { Name = "BR-Chan", Rel = f, Sex = "female", Mods = new (string, string)[0] },
            new FieldFixture { Name = "HERO107", Rel = m, Sex = "male", Mods = new (string, string)[0] },
            new FieldFixture { Name = "chain-rich", Rel = f, Sex = "female", Mods = new[] { ("coord.clothes.bottom.item", "illusion.hs2#4"), ("chara.hair.back.item", ".0.k1t0k1tn.HAIR.Straight2#6660012") } },
        };
        var only = Arg("-fixtures");
        if (only != null) l = l.Where(x => only.Split(',').Contains(x.Name)).ToList();
        return l;
    }

    static readonly (int g, int c, int n, string name)[] FieldAnims = { (19, 0, 0, "Idle_00"), (11, 5, 0, "dance_00"), (19, 1, 11, "Chair_A") };

    /// <summary>True when the machine's load outside Unity before the run (-loadBefore, the largest of the wrapper's samples, %) was under 15.</summary>
    static bool QuietBefore(out string what)
    {
        var a = Arg("-loadBefore");
        if (a == null || !double.TryParse(a, System.Globalization.NumberStyles.Float, IC, out double l)) { what = "load before the run unknown"; return false; }
        what = $"load before the run {F(l, 0)} % outside Unity";
        return l < 15.0;
    }

    static string KeyOf(JObject r) => (string)r?["key"] ?? (string)r?["added"]?[0]?["key"];

    /// <summary>Real time waits (rule 7): pump frames with 1 ms sleeps until done, at most 120 s.</summary>
    static bool WaitReal(FieldHost h, Func<bool> done, double capS = 120)
    {
        var sw = Stopwatch.StartNew();
        while (!done())
        {
            if (sw.Elapsed.TotalSeconds > capS) return false;
            if (h != null) h.Frames(1);
            System.Threading.Thread.Sleep(1);
        }
        return true;
    }

    // ------------------------------------------------------------ tallies

    sealed class FieldTally
    {
        public long N, InTrue, InCaught, OutTrue, OutCalledIn, Answered;
        public long FitInTrue, FitInCaught;
        public long AgreeN, Agree, WarmSame, WarmN;
        public long AgreeBandN, AgreeBand, VInTrue, VInCaught, VOutTrue, VOutCalledIn;
        public readonly List<float> Err = new List<float>(), Ic2Diff = new List<float>(), Ic2MeshDiff = new List<float>();
        public void Add(FieldTally o)
        {
            N += o.N; InTrue += o.InTrue; InCaught += o.InCaught; OutTrue += o.OutTrue; OutCalledIn += o.OutCalledIn; Answered += o.Answered;
            FitInTrue += o.FitInTrue; FitInCaught += o.FitInCaught; AgreeN += o.AgreeN; Agree += o.Agree; WarmSame += o.WarmSame; WarmN += o.WarmN;
            AgreeBandN += o.AgreeBandN; AgreeBand += o.AgreeBand; VInTrue += o.VInTrue; VInCaught += o.VInCaught; VOutTrue += o.VOutTrue; VOutCalledIn += o.VOutCalledIn;
            Err.AddRange(o.Err); Ic2Diff.AddRange(o.Ic2Diff); Ic2MeshDiff.AddRange(o.Ic2MeshDiff);
        }
        public double Caught => InTrue == 0 ? double.NaN : 100.0 * InCaught / InTrue;
        public double FalseIn => OutTrue == 0 ? double.NaN : 100.0 * OutCalledIn / OutTrue;
        public double FitCaught => FitInTrue == 0 ? double.NaN : 100.0 * FitInCaught / FitInTrue;
        public double Agreement => AgreeN == 0 ? double.NaN : 100.0 * Agree / AgreeN;
        public string Text()
        {
            Err.Sort(); Ic2Diff.Sort(); Ic2MeshDiff.Sort();
            return $"probes {N} (answered {Answered}); inside {InTrue} caught {F(Caught, 2)} %; outside {OutTrue} called inside {F(FalseIn, 3)} %; " +
                   $"|d_skinned - d_posed| (|d_posed| < 0.1, n {Err.Count}) p50 {F(Q(Err, 0.5), 4)} p90 {F(Q(Err, 0.9), 4)} p99 {F(Q(Err, 0.99), 4)} max {(Err.Count > 0 ? F(Err.Last(), 4) : "-")}; " +
                   $"fitted shapes catch {F(FitCaught, 1)} % of {FitInTrue}; IC2 agreement {F(Agreement, 2)} % of {AgreeN} (outside |d_posed| <= 0.0125: {F(AgreeBandN == 0 ? double.NaN : 100.0 * AgreeBand / AgreeBandN, 2)} % of {AgreeBandN}; the vertex form against the posed field: catches {F(VInTrue == 0 ? double.NaN : 100.0 * VInCaught / VInTrue, 2)} %, calls {F(VOutTrue == 0 ? double.NaN : 100.0 * VOutCalledIn / VOutTrue, 3)} % of the outside inside), |d_node - d_vertex| p90 {F(Q(Ic2Diff, 0.9), 4)} p99 {F(Q(Ic2Diff, 0.99), 4)} (the vertex form's mesh-space d against its world d: p90 {F(Q(Ic2MeshDiff, 0.9), 4)}, the stretch rule's size); warm = cold {WarmSame}/{WarmN}";
        }
    }

    // ------------------------------------------------------------ the parts' arrays

    static List<BodyFieldPart> PartsNow(ClothChara cs, List<IDisposable> owned) => (List<BodyFieldPart>)BodyPartsM.Invoke(cs, new object[] { owned });

    /// <summary>The raw vertices of a part posed now (blend shapes, then the blended skin matrix), in double.</summary>
    static float3[] RawPosed(BodyFieldPart p)
    {
        int nv = p.Vertices.Length;
        var o = new float3[nv];
        int nb = p.BlendWeights.IsCreated ? p.BlendWeights.Length : 0;
        for (int v = 0; v < nv; v++)
        {
            float3 x = p.Vertices[v];
            for (int k = 0; k < nb; k++) x += p.BlendWeights[k] * p.BlendDeltas[k * nv + v];
            float4x4 m = float4x4.zero;
            int4 b = p.BoneIndex[v]; float4 w = p.BoneWeight[v];
            for (int k = 0; k < 4; k++) if (w[k] > 0f && b[k] >= 0 && b[k] < p.SkinMatrices.Length) m += w[k] * p.SkinMatrices[b[k]];
            o[v] = math.transform(m, x);
        }
        return o;
    }

    sealed class VertexGrid
    {
        readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
        readonly float3[] v;
        const float Cell = 0.1f;
        static long Key(int3 c) => ((long)(c.x & 0x1FFFFF) << 42) | ((long)(c.y & 0x1FFFFF) << 21) | (long)(c.z & 0x1FFFFF);
        public VertexGrid(float3[] verts)
        {
            v = verts;
            for (int i = 0; i < v.Length; i++)
            {
                long k = Key((int3)math.floor(v[i] / Cell));
                if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<int>();
                l.Add(i);
            }
        }
        public int Nearest(float3 q)
        {
            int3 c = (int3)math.floor(q / Cell);
            int best = -1; float bd = float.MaxValue;
            for (int r = 1; r <= 4 && best < 0; r++)
                for (int dx = -r; dx <= r; dx++) for (int dy = -r; dy <= r; dy++) for (int dz = -r; dz <= r; dz++)
                        if (cells.TryGetValue(Key(c + new int3(dx, dy, dz)), out var l))
                            foreach (int i in l) { float d = math.distancesq(v[i], q); if (d < bd) { bd = d; best = i; } }
            return best;
        }
    }

    /// <summary>S0-4's nearest-vertex form: the weights of the nearest posed raw vertex, the inverse of their blended matrix, the skinned field's
    /// mesh-space distance (and the world distance by the kernel's stretch rule).</summary>
    static bool VertexForm(SkinnedField f, BodyFieldPart p, VertexGrid g, float3 q, out float dWorld, out float dMesh)
    {
        dWorld = dMesh = float.NaN;
        int k = g.Nearest(q);
        if (k < 0) return false;
        int4 b = p.BoneIndex[k]; float4 w = p.BoneWeight[k];
        float4x4 m = float4x4.zero;
        for (int j = 0; j < 4; j++) if (w[j] > 0f && b[j] >= 0 && b[j] < p.SkinMatrices.Length) m += w[j] * p.SkinMatrices[b[j]];
        if (!SkinnedQuery.InverseAffine(m, out float4x4 inv)) return false;
        float3 mm = math.transform(inv, q);
        if (!f.Sample(mm, out float d, out float3 gr) || d <= -f.Field.Band || d >= f.Field.Band) return false;
        float gl = math.length(gr);
        if (!(gl > 1e-12f)) return false;
        float3 nw = math.mul(math.transpose(new float3x3(inv.c0.xyz, inv.c1.xyz, inv.c2.xyz)), gr / gl);
        dMesh = d;
        dWorld = d / math.length(nw);
        return true;
    }

    // ------------------------------------------------------------ the part

    static void Field_A_SkinnedField()
    {
        var all = new FieldTally();
        var perFixture = new List<string>();
        foreach (var fx in FieldFixtures())
        {
            current = "IC1";
            rep.AppendLine();
            rep.AppendLine($"== fixture {fx.Name}");
            FieldFixtureRun(fx, all, perFixture);
        }
        current = "IC1";
        rep.AppendLine();
        rep.AppendLine("== IC1 / IC2 over every fixture");
        Info("ALL: " + all.Text());
        foreach (var l in perFixture) Info(l);
        Check("IC1 the skinned fields (body + head) against the posed field: catches >= 99 %, false inside <= 0.5 %, |error| p90 <= 0.02 (control: the fitted shapes catch < 70 %)",
              all.InTrue > 0 && all.OutTrue > 0 && all.Caught >= 99.0 && all.FalseIn <= 0.5 && Q(all.Err, 0.9) <= 0.02f && all.FitCaught < 70.0,
              $"inside {all.InTrue} caught {F(all.Caught, 2)} %, outside {all.OutTrue} false inside {F(all.FalseIn, 3)} %, error p90 {F(Q(all.Err, 0.9), 4)}; fitted shapes catch {F(all.FitCaught, 1)} %");
        current = "IC2";
        double band = all.AgreeBandN == 0 ? double.NaN : 100.0 * all.AgreeBand / all.AgreeBandN;
        Check("IC2 the per-node iterative query against the nearest-vertex form: classification agreement >= 99 % on IC1's population (|d_posed| > 0.0125; every probe printed), |d| p90 <= 0.01 (the lead's ruling of 14:5x)",
              all.AgreeBandN > 0 && band >= 99.0 && Q(all.Ic2Diff, 0.9) <= 0.01f,
              $"agreement {F(band, 2)} % of {all.AgreeBandN} (every probe: {F(all.Agreement, 2)} % of {all.AgreeN}); p90 {F(Q(all.Ic2Diff, 0.9), 4)}");
    }

    static void FieldFixtureRun(FieldFixture fx, FieldTally all, List<string> perFixture)
    {
        var h = NewFieldHost(fx.Name);
        string k = KeyOf(h.Ok(new { cmd = "chara.load", path = fx.Rel, sex = fx.Sex }, "chara.load " + fx.Name));
        foreach (var (path, rf) in fx.Mods) h.Ok(new { cmd = "chara.edit.item", key = k, path, @ref = rf }, "edit " + path);
        h.Ok(new { cmd = "chara.motion", key = k, look = false }, "look off");
        h.Frames(10);
        if (h.Failed.Length > 0) Info("calls failed: " + h.Failed);
        var run = h.Part.Bake(k, 0.05f);
        WaitReal(h, () => run.Done);
        var cs = h.Part.CharaState(k);
        var r = h.Rt.FindChara(k);
        if (cs == null || r == null) { Check(fx.Name + ": the character's cloth state", false); return; }
        var db = r.Motion.Get<DynamicBoneStage>();
        int chains = db?.Chains.Count(c => c.Active) ?? 0, particles = db?.Chains.Where(c => c.Active).Sum(c => c.ParticleCount) ?? 0;
        var renderers = (List<SkinnedMeshRenderer>)BodyRenderersM.Invoke(cs, null);
        Info($"{fx.Name}: HS2 chains active {chains}, particles {particles}; body renderers {string.Join(", ", renderers.Select(x => x.name + " " + x.sharedMesh.vertexCount))}");
        var owned = new List<IDisposable>();
        var fields = new List<SkinnedField>();
        GarmentSurface garments = null, garmentsB = null;
        try
        {
            var parts = PartsNow(cs, owned);
            // IT6: the two bakes scheduled together, awaited by real time
            current = "IT6";
            string load = Load();
            var sw = Stopwatch.StartNew();
            var bakes = parts.Select(p => SkinnedField.Schedule(p, 0.05f)).ToList();
            bool ok = WaitReal(null, () => bakes.All(b => b.IsCompleted));
            foreach (var b in bakes) fields.Add(b.Complete());
            double ms = sw.Elapsed.TotalMilliseconds;
            Measure($"IT6 {fx.Name}: skinned fields body + head baked in {F(ms, 1)} ms ({load}; bar <= 900 ms; per field " +
                    string.Join(", ", fields.Select((f, i) => $"{renderers[i].name} {F(f.Field.Ms, 1)} ms (skin+weld {F(f.Field.MsSkin, 1)}, structure {F(f.Field.MsStructure, 1)}, jobs {F(f.Field.MsFill, 1)})")) + ")");
            // a time is judged only on a quiet machine (the common rule): the wrapper's reading outside Unity before the run, -loadBefore <max %>
            if (QuietBefore(out string quiet)) Check($"IT6 {fx.Name}: the skinned fields' bake (body + head) <= 900 ms ({quiet})", ok && ms <= 900.0, F(ms, 1) + " ms");
            else Info($"IT6 {fx.Name}: {F(ms, 1)} ms read under load ({quiet}): not judged");
            current = "IT8";
            foreach (var (f, i) in fields.Select((f, i) => (f, i)))
                Measure($"IT8 {fx.Name} {renderers[i].name}: grid {f.Field.Dims.x}x{f.Field.Dims.y}x{f.Field.Dims.z} = {f.Field.Nodes} nodes (dense {F(f.Field.Nodes * 4.0 / 1048576.0, 2)} MB, kept block-sparse {F(f.Field.SparseBytes / 1048576.0, 2)} MB), band nodes {f.Field.BandNodes}, weight nodes {f.Field.WeightNodes}, weights + lookup {F(f.Field.WeightBytes / 1048576.0, 2)} MB, field total {F(f.Bytes / 1048576.0, 2)} MB (7.1's EW8 bar 24 MB a field); bones {f.Bones}; surface {f.Field.SurfaceVertices} vertices {f.Field.SurfaceTriangles} triangles");
            // the weighted bake's distances are the plain bake's to the bit
            current = "IC0";
            for (int i = 0; i < parts.Count; i++)
            {
                var plain = parts[i]; plain.SkinMatrices = default;
                using (var pf = BodyField.Bake(new[] { plain }, 0.05f))
                {
                    var sf = fields[i].Field;
                    bool same = pf.Nodes == sf.Nodes && sf.Sparse;
                    int sy = sf.Dims.x, sz = sf.Dims.x * sf.Dims.y;
                    for (int n = 0; same && n < pf.Nodes; n++) same = math.asuint(pf.Grid[n]) == math.asuint(sf.At(n % sy, (n / sy) % sf.Dims.y, n / sz));
                    Check($"IC0 {fx.Name} {renderers[i].name}: the bake with weights gives the plain mesh-space bake's grid bit for bit (read through its block-sparse form)", same && fields[i].Field.WeightNodes == fields[i].Field.BandNodes,
                          $"{pf.Nodes} nodes, band {pf.BandNodes}, weight nodes {fields[i].Field.WeightNodes}");
                }
            }
            // the garments (IT5)
            garments = new GarmentSurface();
            // B: the same garments for the time rows' comparison (K3's form: the points X and A with K3's global reach)
            garmentsB = new GarmentSurface();
            var gSlots = new List<(int slot, SkinnedMeshRenderer smr)>();
            var ctx = r.Context;
            for (int kind = 0; kind < ctx.Clothes.Length; kind++)
            {
                var go = ctx.Clothes[kind];
                if (!go) continue;
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    var mesh = smr.sharedMesh;
                    if (!mesh || !mesh.isReadable || !smr.enabled) continue;
                    var v = new NativeArray<float3>(mesh.vertices.Select(x => (float3)x).ToArray(), Allocator.TempJob);
                    var ind = new NativeArray<int>(mesh.triangles, Allocator.TempJob);
                    var bw = mesh.boneWeights;
                    var bi = new NativeArray<int4>(bw.Select(w => new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3)).ToArray(), Allocator.TempJob);
                    var bwt = new NativeArray<float4>(bw.Select(w => new float4(w.weight0, w.weight1, w.weight2, w.weight3)).ToArray(), Allocator.TempJob);
                    try
                    {
                        if (bw.Length != v.Length) continue;
                        int slot = garments.Add(v, ind, bi, bwt, mesh.bindposes.Length);
                        int slotB = garmentsB.Add(v, ind, bi, bwt, mesh.bindposes.Length);
                        if (slotB != slot) throw new InvalidOperationException($"the comparison surface's slot {slotB} is not {slot}");
                        if (slot >= 0) gSlots.Add((slot, smr));
                    }
                    finally { v.Dispose(); ind.Dispose(); bi.Dispose(); bwt.Dispose(); }
                }
            }
            var skinBuf = new Dictionary<int, NativeArray<float4x4>>();
            void GatherGarmentSkin()
            {
                foreach (var (slot, smr) in gSlots)
                {
                    var bones = smr.bones; var bp = smr.sharedMesh.bindposes;
                    if (!skinBuf.TryGetValue(slot, out var buf)) skinBuf[slot] = buf = new NativeArray<float4x4>(bp.Length, Allocator.Persistent);
                    for (int i = 0; i < bp.Length; i++) buf[i] = i < bones.Length && bones[i] ? (float4x4)(bones[i].localToWorldMatrix * bp[i]) : float4x4.zero;
                    garments.SetSkin(slot, buf);
                    garmentsB.SetSkin(slot, buf);
                }
            }
            try
            {
                for (int i = 0; i < fields.Count; i++) fields[i].SetSkin(parts[i].SkinMatrices, true);
                GatherGarmentSkin();
                garments.Update(0.3f);
                garmentsB.Update(0.3f);
                var osw = Stopwatch.StartNew();
                garments.Orient(fields);
                double orientMs = osw.Elapsed.TotalMilliseconds;
                garmentsB.Orient(fields);
                Info($"{fx.Name}: garments {gSlots.Count} renderers ({string.Join(", ", gSlots.Select(g => g.smr.name + " " + g.smr.sharedMesh.vertexCount))}), {garments.Vertices} vertices, {garments.Triangles} triangles, active {garments.ActiveTriangles}; " +
                     $"oriented by the fields {string.Join(", ", gSlots.Select(g => garments.Oriented(g.slot) + "/" + (g.smr.sharedMesh.triangles.Length / 3)))} in {F(orientMs, 1)} ms");

                var tally = new FieldTally();
                var qTimesCold = new List<double>(); var qTimesWarm = new List<double>();
                foreach (var an in FieldAnims)
                {
                    h.Ok(new { cmd = "chara.anime", key = k, group = an.g, category = an.c, no = an.n, time = 0f, speed = 1f }, "anime " + an.name);
                    h.Frames(60);
                    var at = new FieldTally();
                    for (int s = 0; s < 12; s++)
                    {
                        h.Frames(20);
                        if (s % 3 != 0) continue;
                        Moment(cs, r, db, fields, at, qTimesCold, qTimesWarm);
                    }
                    Info($"{fx.Name} {an.name}: {at.Text()}");
                    tally.Add(at);
                }
                current = "IC1";
                Info($"{fx.Name} ALL: {tally.Text()}");
                perFixture.Add($"{fx.Name}: inside {tally.InTrue} caught {F(tally.Caught, 2)} %, outside {tally.OutTrue} false inside {F(tally.FalseIn, 3)} %, error p90 {F(Q(tally.Err, 0.9), 4)}, fitted {F(tally.FitCaught, 1)} %, IC2 agreement {F(tally.Agreement, 2)} % p90 {F(Q(tally.Ic2Diff, 0.9), 4)}");
                all.Add(tally);
                current = "IT7";
                string ld = Load();
                Measure($"IT7 {fx.Name}: the skinned-field query in Burst (one thread): cold (no node, the nearest bone first) median {F(Med(qTimesCold), 3)} us, warm (the previous node) median {F(Med(qTimesWarm), 3)} us a query ({ld}; S0-4 managed 2.0-2.5 us)");

                // IT5 and the kernel's frame (a first read for IT2-IT4): the fixture's chains as kernel instances (one a part), their bones
                // left to the pose sources (the HS2 chains off), dance_00, 7 rounds of 60 frames, the median of the round medians
                current = "IT5";
                var inst = KernelInstances(db);
                try
                {
                    h.Ok(new { cmd = "chara.anime", key = k, group = 11, category = 5, no = 0, time = 0f, speed = 1f }, "dance_00");
                    h.Frames(60);
                    var col = new ChainCollision { Garments = garments };
                    var prm = ChainSettings.Defaults;
                    if (Arg("-elasticDepenetration") != null || Array.IndexOf(TestArgs.Get(), "-elasticDepenetration") >= 0) prm.ElasticDepenetration = true;   // K6's comparison run
                    if (Array.IndexOf(TestArgs.Get(), "-freeAir") >= 0) { prm.CollideBody = false; prm.CollideClothes = false; }   // K6's free-air comparison
                    if (Array.IndexOf(TestArgs.Get(), "-noBody") >= 0) prm.CollideBody = false;   // K6's contact-kind split
                    if (Array.IndexOf(TestArgs.Get(), "-noClothes") >= 0) prm.CollideClothes = false;
                    int totalParticles = inst.Sum(x => x.S.Count);
                    foreach (var x in inst) { x.Pose(); x.S.Reset(); }
                    string l0 = Load();
                    var gather = new List<double>(); var gsurf = new List<double>(); var chain = new List<double>(); var whole = new List<double>();
                    int contacts = 0, inside = 0, activeTris = 0;
                    var stage = new double[4]; var stageSum = new double[4]; int stageN = 0;
                    var stageSumB = new double[4]; int stageNB = 0;
                    var reachSeen = new List<float>(); var sphereReach = new List<float>();
                    var gsurfB = new List<double>(); int activeTrisB = 0;
                    bool energyTrace = Array.IndexOf(TestArgs.Get(), "-energyTrace") >= 0;
                    var resetFrameMs = new List<double>();
                    var heldX = new List<float>(); var heldO = new List<float>(); var freeO = new List<float>(); var heldTrace = new List<string>(); int traced = 0;
                    var heldShortO = new List<float>(); var heldLongO = new List<float>(); string bigSphere = ""; float bigReach = 0f;
                    var shortFreeO = new List<float>(); var portTurn = new List<float>();
                    // the particles riding on their parents' targets or taking no garment contacts (the lead's 17:3x ruling; hair.status's finding)
                    var shortCounts = new StringBuilder();
                    for (int q = 0; q < inst.Count; q++)
                    {
                        int noGarment = ChainSolver.ShortSegments(inst[q].S, prm, out int riding);
                        shortCounts.Append($"{inst[q].Key}: {riding} riding, {noGarment} without garment contacts of {inst[q].S.Count}; ");
                    }
                    Info($"{fx.Name}: rest shorter than a contact distance (riding on the parent's target: rest < r; no garment contacts: rest < max(r + gap, deep)): {shortCounts}");
                    var anchorV = new float3[inst.Count][]; int sinceReset = 0; float relEarly = 0f, relLate = 0f; string relEarlyAt = "-";
                    var flungTrace = new List<string>();
                    int nSpheres = inst.Sum(x => ChainSolver.SimulatedCount(x.S));
                    float sceneTime = 0f;
                    for (int ro = 0; ro < 7; ro++)
                    {
                        var a1 = new List<double>(); var b1 = new List<double>(); var c1 = new List<double>(); var w1 = new List<double>(); var bB = new List<double>();
                        for (int i = 0; i < 60; i++)
                        {
                            h.Frames(1);
                            sceneTime += FieldDt;
                            long t0 = Stopwatch.GetTimestamp();
                            // the frame's inputs (the runtime's part): the chains' animated pose, the body's and the garments' skin matrices
                            float3 lo = new float3(float.MaxValue), hi = new float3(float.MinValue);
                            foreach (var x in inst) { x.Pose(); for (int q = 0; q < x.S.Count; q++) { lo = math.min(lo, x.S.X[q]); hi = math.max(hi, x.S.X[q]); lo = math.min(lo, x.S.A[q]); hi = math.max(hi, x.S.A[q]); } }
                            // a jump reset at the fourth round's start (IJ0: the first 10 frames after it read as after the build)
                            if (ro == 3 && i == 0) { foreach (var x in inst) x.S.Reset(); sinceReset = 0; }
                            // the anchors' velocity over the frame (IJ0: a particle's speed relative to its anchor)
                            for (int q = 0; q < inst.Count; q++)
                            {
                                var S = inst[q].S;
                                if (anchorV[q] == null || anchorV[q].Length != S.Count) anchorV[q] = new float3[S.Count];
                                for (int pi = 0; pi < S.Count; pi++) anchorV[q][pi] = (S.A[pi] - S.A0[pi]) / FieldDt;
                            }
                            var partsNow = PartsNow(cs, owned);
                            for (int f = 0; f < fields.Count; f++) fields[f].SetSkin(partsNow[f].SkinMatrices);
                            foreach (var (slot, smr) in gSlots)
                            {
                                var bb = smr.bounds; bb.Expand(1f);
                                bool on = bb.Intersects(new Bounds((lo + hi) * 0.5f, hi - lo));
                                garments.SetActive(slot, on);
                                garmentsB.SetActive(slot, on);
                            }
                            GatherGarmentSkin();
                            // A (the product): each particle's reach sphere (ChainSolver.GarmentSpheres); B (K3's form, for the comparison): the
                            // particles and animated positions with K3's global reach (the anchor's move counted twice); alternating which runs first;
                            // each timed with its reach (A's spheres, B's K3Reach), a stage split every fourth frame each
                            var pts = new NativeArray<float3>(2 * totalParticles, Allocator.TempJob);
                            int np = 0;
                            foreach (var x in inst) for (int q = 0; q < x.S.Count; q++) { pts[np++] = x.S.X[q]; pts[np++] = x.S.A[q]; }
                            long t1 = Stopwatch.GetTimestamp();
                            double aMs = 0, bMs = 0;
                            void RunA(bool timed)
                            {
                                long x0 = Stopwatch.GetTimestamp();
                                var sph = new NativeArray<float4>(math.max(1, nSpheres), Allocator.TempJob);
                                int ns = 0;
                                foreach (var x in inst) ns += ChainSolver.GarmentSpheres(x.S, prm, 8, sph, ns);
                                var sphv = sph.GetSubArray(0, ns);
                                for (int q = 0, at = 0; q < inst.Count; q++)
                                {
                                    var S = inst[q].S;
                                    for (int pi = 0; pi < S.Count; pi++)
                                    {
                                        if (S.Parent[pi] < 0 || S.Roots[S.ChainOf[pi]].Mode != ChainModes.Simulate) continue;
                                        float w = sph[at++].w;
                                        if (w > bigReach)
                                        {
                                            bigReach = w;
                                            bigSphere = $"frame {ro * 60 + i} instance {q} particle {pi}: reach {F(w, 3)}, |v| {F(math.length(S.V[pi]), 1)} units/s, anchor move {F(math.distance(S.A[pi], S.A0[pi]), 4)}, flags {S.ChainFlags[pi]}, rest {F(S.Len[pi], 4)}, X {P3s(S.X[pi])}, A {P3s(S.A[pi])}";
                                        }
                                    }
                                }
                                if (!timed) garments.Update(0.05f, sphv);
                                else { garments.UpdateTimed(0.05f, sphv, stage); for (int q = 0; q < 4; q++) stageSum[q] += stage[q]; stageN++; }
                                aMs = (Stopwatch.GetTimestamp() - x0) * 1000.0 / Stopwatch.Frequency;
                                float rmax = 0f; for (int q = 0; q < ns; q++) rmax = math.max(rmax, sph[q].w);
                                sphereReach.Add(rmax);
                                sph.Dispose();
                            }
                            void RunB(bool timed)
                            {
                                long x0 = Stopwatch.GetTimestamp();
                                float prB = 0f;
                                foreach (var x in inst) prB = math.max(prB, K3Reach(x.S, prm, 8));
                                if (!timed) garmentsB.Update(0.05f, pts, prB);
                                else { garmentsB.UpdateTimed(0.05f, pts, prB, stage); for (int q = 0; q < 4; q++) stageSumB[q] += stage[q]; stageNB++; }
                                bMs = (Stopwatch.GetTimestamp() - x0) * 1000.0 / Stopwatch.Frequency;
                                reachSeen.Add(prB);
                            }
                            int phase = i % 4;
                            if (phase == 0 || phase == 2) { RunA(phase == 2); RunB(false); }
                            else { RunB(phase == 3); RunA(false); }
                            if (phase != 2) b1.Add(aMs);
                            if (phase != 3) bB.Add(bMs);
                            long t2 = Stopwatch.GetTimestamp();
                            pts.Dispose();
                            col.Clear();
                            foreach (var f in fields) col.AddBody(f);
                            var handles = new NativeArray<Unity.Jobs.JobHandle>(inst.Count, Allocator.Temp);
                            // K6's trace (the lead's 19:0x): every particle of chain-rich's instances over the first 11 frames after the build
                            // and after the jump reset, the stage moves over 0.05, the pushes, the depenetration parts, the speeds over 100
                            bool tracing = (fx.Name == "chain-rich" && (ro == 0 || ro == 3) && i < 11) || (fx.Name == "BR-Chan" && ro == 3 && i < 4);
                            for (int q = 0; q < inst.Count; q++)
                            {
                                var pq = prm;
                                if (tracing && (fx.Name == "chain-rich" || inst[q].Key.StartsWith("Hair:0"))) { pq.TraceAll = true; inst[q].S.EnableTrace(65536); }
                                if (energyTrace && fx.Name == "chain-rich" && ro == 0 && i < 3 && inst[q].Key.StartsWith("Hair:0")) { pq.TraceAll = true; pq.TraceMin = 1e-6f; inst[q].S.EnableTrace(131072); }
                                handles[q] = ChainSolver.Schedule(inst[q].S, pq, col, null, 8, sceneTime);
                            }
                            Unity.Jobs.JobHandle.CompleteAll(handles);
                            handles.Dispose();
                            long t3 = Stopwatch.GetTimestamp();
                            double Ms(long x0, long x1) => (x1 - x0) * 1000.0 / Stopwatch.Frequency;
                            a1.Add(Ms(t0, t1)); c1.Add(Ms(t2, t3)); w1.Add(Ms(t0, t1) + aMs + Ms(t2, t3));
                            if (i == 0 && (ro == 0 || ro == 3)) resetFrameMs.Add(Ms(t2, t3));
                            foreach (var x in inst) { contacts += x.S.Contacts; inside += x.S.InsideGarment; }
                            if (energyTrace && fx.Name == "chain-rich" && ro == 0 && i < 3)
                            { foreach (var x in inst) if (x.Key.StartsWith("Hair:0")) flungTrace.Add(EnergyText(x, ro * 60 + i)); }
                            else if (tracing) for (int q = 0; q < inst.Count; q++) { if (fx.Name != "chain-rich" && !inst[q].Key.StartsWith("Hair:0")) continue; string t = TraceAllText(inst[q], q, ro * 60 + i, i < 3); if (t.Length > 0) flungTrace.Add(t); }
                            // IJ0: the largest speed relative to the anchor over the first 10 frames after the build or a jump reset, and after
                            for (int q = 0; q < inst.Count; q++)
                            {
                                var S = inst[q].S;
                                for (int pi = 0; pi < S.Count; pi++)
                                {
                                    if (S.Parent[pi] < 0) continue;
                                    float rv = math.length(S.V[pi] - anchorV[q][pi]);
                                    if (sinceReset < 10) { if (rv > relEarly) { relEarly = rv; relEarlyAt = $"frame {ro * 60 + i} ({sinceReset} after the reset) instance {q} particle {pi}"; } }
                                    else relLate = math.max(relLate, rv);
                                }
                            }
                            sinceReset++;
                            // the output's stretch on contact-held segments (the lead's 16:4x defect): XOut against the simulated X; the worst
                            // ones traced through the output pass stage by stage on copies (the state untouched)
                            for (int q = 0; q < inst.Count; q++)
                            {
                                var S = inst[q].S;
                                for (int pi = 0; pi < S.Count; pi++)
                                {
                                    int pj = S.Parent[pi];
                                    if (pj < 0 || S.Len[pi] < 1e-4f) continue;
                                    bool held = ((S.ChainFlags[pi] | S.ChainFlags[pj]) & ChainState.FlagContact) != 0;
                                    float sx = math.abs(math.distance(S.X[pi], S.X[pj]) / S.Len[pi] - 1f);
                                    float so = math.abs(math.distance(S.XOut[pi], S.XOut[pj]) / S.Len[pi] - 1f);
                                    bool shortSeg = S.Len[pi] < math.max(S.Radius[pi] + prm.GarmentGap, prm.GarmentDeep);
                                    if (held) { heldX.Add(sx); heldO.Add(so); if (shortSeg) heldShortO.Add(so); else heldLongO.Add(so); } else freeO.Add(so);
                                    if (shortSeg && !held) shortFreeO.Add(so);
                                    if (S.Len[pi] < S.Radius[pi])
                                    {
                                        float3 a0 = S.A[pi] - S.A[pj], x0 = S.XOut[pi] - S.XOut[pj];
                                        float la = math.length(a0), lx = math.length(x0);
                                        if (la > 1e-6f && lx > 1e-6f) portTurn.Add(math.degrees(math.acos(math.clamp(math.dot(a0, x0) / (la * lx), -1f, 1f))));
                                    }
                                    if (held && so > 1f && traced < 3)
                                    {
                                        traced++;
                                        heldTrace.Add($"frame {ro * 60 + i} instance {q} particle {pi} (parent {pj}, flags {S.ChainFlags[pi]}/{S.ChainFlags[pj]}, rest {F(S.Len[pi], 4)}): " +
                                                      $"X stretch {F(100 * sx, 2)} %, XOut {F(100 * so, 2)} %; " + TraceOutput(S, prm, col, pi, pj));
                                    }
                                }
                            }
                            activeTris = garments.ActiveTriangles;
                            activeTrisB = garmentsB.ActiveTriangles;
                            foreach (var o in owned) o.Dispose();
                            owned.Clear();
                        }
                        gather.Add(Med(a1)); gsurf.Add(Med(b1)); chain.Add(Med(c1)); whole.Add(Med(w1)); gsurfB.Add(Med(bB));
                    }
                    col.Garments = null;
                    col.Dispose();
                    string l1 = Load();
                    string St(double[] sum, int cnt) => $"occupancy {F(sum[0] / math.max(1, cnt), 4)}, skinning {F(sum[1] / math.max(1, cnt), 4)}, triangles {F(sum[2] / math.max(1, cnt), 4)}, compaction + hash {F(sum[3] / math.max(1, cnt), 4)} ms";
                    Measure($"IT5 {fx.Name}: the garment surface a frame (skinning of the renderers whose bounds + 1 meet the chains' and of the triangles near the chains, the triangles within a particle's reach sphere (ChainSolver.GarmentSpheres, the largest a frame median {F(Med(sphereReach.Select(x => (double)x).ToList()), 3)}, max {F(sphereReach.Count == 0 ? 0f : sphereReach.Max(), 3)}), hash; Burst) median {F(Med(gsurf), 4)} ms " +
                            $"[{string.Join(", ", gsurf.Select(x => F(x, 4)))}], {activeTris} of {garments.Triangles} triangles kept in the last frame ({garments.Vertices} vertices of the active renderers); by stage (completed one by one): {St(stageSum, stageN)}. " +
                            $"Beside it K3's form (the points X and A with K3's global reach, median {F(Med(reachSeen.Select(x => (double)x).ToList()), 3)}, max {F(reachSeen.Count == 0 ? 0f : reachSeen.Max(), 3)}; the same frames, alternating which runs first): median {F(Med(gsurfB), 4)} ms " +
                            $"[{string.Join(", ", gsurfB.Select(x => F(x, 4)))}], {activeTrisB} triangles kept; by stage: {St(stageSumB, stageNB)} ({l0} / {l1})");
                    Measure($"K1 {fx.Name} (a first read for IT2-IT4, the kernel only): {inst.Count} instances, {totalParticles} particles, dance_00: the chain jobs (8 substeps, body fields + garments) median {F(Med(chain), 4)} ms " +
                            $"[{string.Join(", ", chain.Select(x => F(x, 4)))}]; the garment surface {F(Med(gsurf), 4)} ms; the inputs gathered on the main thread (test code: bones, body and garment skin matrices) {F(Med(gather), 4)} ms; " +
                            $"all {F(Med(whole), 4)} ms; contacts {contacts}, left inside a garment {inside} particle-frames ({l0} / {l1})");
                    Check($"IT5 {fx.Name}: the garment surface has triangles near the chains and the chains met it", activeTris > 0 && contacts > 0, $"{activeTris} triangles, {contacts} contacts");
                    {
                        string Pc(List<float> l) { if (l.Count == 0) return "-"; var o = l.OrderBy(v => v).ToList(); return $"p50 {F(100 * Q(o, 0.5), 3)} %, p90 {F(100 * Q(o, 0.9), 3)} %, p99 {F(100 * Q(o, 0.99), 3)} %, max {F(100 * o[o.Count - 1], 2)} %"; }
                        var ho = heldLongO.OrderBy(v => v).ToList();
                        float p99 = ho.Count == 0 ? 0f : Q(ho, 0.99), mx = ho.Count == 0 ? 0f : ho[ho.Count - 1];
                        current = "IC8";
                        string ic8 = $"held with rest >= the child's contact distance {ho.Count} segment-frames: XOut {Pc(heldLongO)}; all held {heldO.Count}: XOut {Pc(heldO)}, X {Pc(heldX)}; " +
                                     $"rest shorter (printed): held {heldShortO.Count} XOut {Pc(heldShortO)}, not held {shortFreeO.Count} XOut {Pc(shortFreeO)}; the port's turn of the riding segments (deg) {PcDeg(portTurn)}; contact-free {freeO.Count}: XOut {Pc(freeO)}";
                        if (fx.Name == "chain-rich")
                            Check($"IC8 {fx.Name}: the output's stretch on contact-held segments whose rest is at least the child's contact distance (what the port reads; dance_00) p99 <= 25 %, max <= 100 % (the lead's 16:4x bar, 17:3x population; control: held segment-frames > 1000)",
                                  ho.Count > 1000 && p99 <= 0.25f && mx <= 1f, ic8);
                        else Info($"IC8 {fx.Name} (printed): {ic8}");
                        Info($"IC8 {fx.Name}: the largest reach sphere: {bigSphere}");
                        current = "IJ0";
                        string ij0 = $"the largest over the first 10 frames after the build and after a jump reset {F(relEarly, 1)} units/s at {relEarlyAt}; over the other frames {F(relLate, 1)} units/s";
                        // the lead's 21:0x rule: BR-Chan judged (<= 100); chain-rich's Straight2 a named WARN over 100 (a known weak point for the trial:
                        // a reset with the animated pose inside the body and garments; the HS2 chain's reference printed beside in IJ0's HS2 lines)
                        if (fx.Name == "BR-Chan") Check($"IJ0 {fx.Name}: no particle's speed relative to its anchor above 100 units/s in the first 10 frames after the build or a jump reset (the lead's 17:1x bar)", relEarly <= 100f, ij0);
                        else if (fx.Name == "chain-rich" && relEarly > 100f) Warn($"IJ0 {fx.Name}: Straight2 over 100 units/s in the first 10 frames after the build or a jump reset (a named weak point, the lead's 21:0x): {ij0}");
                        else Info($"IJ0 {fx.Name} (printed): {ij0}");
                        foreach (var t in flungTrace) Info($"IJ0t {fx.Name}: {t}");
                        {
                            // the lead's 21:0x: the reset frame's extra time (the warm-start's cost): the chain jobs on the build's and the jump reset's
                            // frames against the median frame; judged (<= 2 ms in the Editor) on chain-rich when a warm-start runs
                            double med = Med(chain), extra = resetFrameMs.Count == 0 ? 0 : resetFrameMs.Max() - med;
                            string wt = $"the reset frames' chain jobs {string.Join(" / ", resetFrameMs.Select(x => F(x, 3)))} ms against the median frame {F(med, 3)} ms: extra {F(extra, 3)} ms";
                            current = "IT9w";
                            Info($"IT9w {fx.Name} (printed): {wt}");
                            current = "IJ0";
                        }
                        current = "IT5";
                        foreach (var t in heldTrace) Info($"IC8t {fx.Name}: {t}");
                        current = "IT5";
                    }
                    // the chain jobs' share by collider (3 rounds of 60 frames each): body fields + garments, body fields only, no collider
                    var share = new StringBuilder();
                    foreach (var (body, clothes, name) in new[] { (true, true, "body + garments"), (true, false, "body fields only"), (false, false, "no collider") })
                    {
                        var p2 = ChainSettings.Defaults; p2.CollideBody = body; p2.CollideClothes = clothes;
                        var med = new List<double>();
                        var col2 = new ChainCollision { Garments = clothes ? garments : null };
                        try
                        {
                            for (int ro = 0; ro < 3; ro++)
                            {
                                var c2 = new List<double>();
                                for (int i = 0; i < 60; i++)
                                {
                                    h.Frames(1);
                                    sceneTime += FieldDt;
                                    float3 lo = new float3(float.MaxValue), hi = new float3(float.MinValue);
                                    foreach (var x in inst) { x.Pose(); for (int q = 0; q < x.S.Count; q++) { lo = math.min(lo, math.min(x.S.X[q], x.S.A[q])); hi = math.max(hi, math.max(x.S.X[q], x.S.A[q])); } }
                                    var partsNow = PartsNow(cs, owned);
                                    for (int f = 0; f < fields.Count; f++) fields[f].SetSkin(partsNow[f].SkinMatrices);
                                    GatherGarmentSkin();
                                    var sph2 = new NativeArray<float4>(math.max(1, nSpheres), Allocator.TempJob);
                                    int ns2 = 0;
                                    foreach (var x in inst) ns2 += ChainSolver.GarmentSpheres(x.S, p2, 8, sph2, ns2);
                                    garments.Update(0.05f, sph2.GetSubArray(0, ns2));
                                    sph2.Dispose();
                                    col2.Clear();
                                    if (body) foreach (var f in fields) col2.AddBody(f);
                                    long t2 = Stopwatch.GetTimestamp();
                                    var handles = new NativeArray<Unity.Jobs.JobHandle>(inst.Count, Allocator.Temp);
                                    for (int q = 0; q < inst.Count; q++) handles[q] = ChainSolver.Schedule(inst[q].S, p2, col2, null, 8, sceneTime);
                                    Unity.Jobs.JobHandle.CompleteAll(handles);
                                    handles.Dispose();
                                    c2.Add((Stopwatch.GetTimestamp() - t2) * 1000.0 / Stopwatch.Frequency);
                                    foreach (var o in owned) o.Dispose();
                                    owned.Clear();
                                }
                                med.Add(Med(c2));
                            }
                        }
                        finally { col2.Garments = null; col2.Dispose(); }
                        share.Append($"{name} {F(Med(med), 4)} ms; ");
                    }
                    Measure($"K1 {fx.Name}: the chain jobs by collider (3 rounds of 60 frames, the median): {share}({Load()})");
                    {
                        // the lead's 21:2x time read (printed since K7, the lead's 21:3x): the output pass's share. XOut (two rounds of the length
                        // pass and the contacts on a copy) is not read back by the simulation, so frames alternating between the product's pass and
                        // none keep one trajectory: 3 rounds of 60 frames, body fields + garments
                        var pOn = ChainSettings.Defaults; var pOff = ChainSettings.Defaults; pOff.LengthAfterContacts = ChainLengthPass.None;
                        var onMs = new List<double>(); var offMs = new List<double>();
                        var col3 = new ChainCollision { Garments = garments };
                        try
                        {
                            for (int ro = 0; ro < 3; ro++)
                            {
                                var cOn = new List<double>(); var cOff = new List<double>();
                                for (int i = 0; i < 60; i++)
                                {
                                    h.Frames(1);
                                    sceneTime += FieldDt;
                                    foreach (var x in inst) x.Pose();
                                    var partsNow = PartsNow(cs, owned);
                                    for (int f = 0; f < fields.Count; f++) fields[f].SetSkin(partsNow[f].SkinMatrices);
                                    GatherGarmentSkin();
                                    var sph3 = new NativeArray<float4>(math.max(1, nSpheres), Allocator.TempJob);
                                    int ns3 = 0;
                                    foreach (var x in inst) ns3 += ChainSolver.GarmentSpheres(x.S, pOn, 8, sph3, ns3);
                                    garments.Update(0.05f, sph3.GetSubArray(0, ns3));
                                    sph3.Dispose();
                                    col3.Clear();
                                    foreach (var f in fields) col3.AddBody(f);
                                    bool noPass = (i & 1) == 1;
                                    long t2 = Stopwatch.GetTimestamp();
                                    var handles = new NativeArray<Unity.Jobs.JobHandle>(inst.Count, Allocator.Temp);
                                    for (int q = 0; q < inst.Count; q++) handles[q] = ChainSolver.Schedule(inst[q].S, noPass ? pOff : pOn, col3, null, 8, sceneTime);
                                    Unity.Jobs.JobHandle.CompleteAll(handles);
                                    handles.Dispose();
                                    (noPass ? cOff : cOn).Add((Stopwatch.GetTimestamp() - t2) * 1000.0 / Stopwatch.Frequency);
                                    foreach (var o in owned) o.Dispose();
                                    owned.Clear();
                                }
                                onMs.Add(Med(cOn)); offMs.Add(Med(cOff));
                            }
                        }
                        finally { col3.Garments = null; col3.Dispose(); }
                        Measure($"K1 {fx.Name}: the output pass (the lead's 21:2x; frames alternating on one trajectory, 3 rounds of 30 + 30 frames, the median): the chain jobs (body + garments) with the product's pass {F(Med(onMs), 4)} ms, without it {F(Med(offMs), 4)} ms: the pass {F(Med(onMs) - Med(offMs), 4)} ms ({Load()})");
                    }
                    {
                        // K7 (the lead's 21:4x): the garment contacts' split and the runtime's form, frames alternating on one trajectory (every
                        // variant gives the same bits: K7's checks), 3 rounds of 60 frames (10 a variant), body fields + garments. Variants:
                        // 0 the product (one job an instance after the surface completed, as the K1 lines); 1 the garment broadphase run twice;
                        // 2 without (4')'s skip; 3 the runtime's form timed with the surface (the surface scheduled, the instances as one group
                        // job on its handle); 4 the K6 form timed with the surface (the surface completed, then one job an instance); 5 the
                        // candidates counted (not timed)
                        var colK7 = new ChainCollision { Garments = garments };
                        var dataK7 = new ChainSubstep[inst.Count];
                        var roundsK7 = new List<double>[5];
                        for (int q = 0; q < 5; q++) roundsK7[q] = new List<double>();
                        long testedK7 = 0, failK7 = 0, skipK7 = 0;
                        double ElapsedK7(long since) => (Stopwatch.GetTimestamp() - since) * 1000.0 / Stopwatch.Frequency;
                        try
                        {
                            for (int ro = 0; ro < 3; ro++)
                            {
                                var framesK7 = new List<double>[5];
                                for (int q = 0; q < 5; q++) framesK7[q] = new List<double>();
                                for (int i = 0; i < 60; i++)
                                {
                                    h.Frames(1);
                                    sceneTime += FieldDt;
                                    foreach (var x in inst) x.Pose();
                                    var partsNow = PartsNow(cs, owned);
                                    for (int f = 0; f < fields.Count; f++) fields[f].SetSkin(partsNow[f].SkinMatrices);
                                    GatherGarmentSkin();
                                    colK7.Clear();
                                    foreach (var f in fields) colK7.AddBody(f);
                                    int variant = i % 6;
                                    var pv = ChainSettings.Defaults;
                                    pv.BroadphaseTwice = variant == 1; pv.NoGarmentSkip = variant == 2; pv.CountGarment = variant == 5;
                                    var sphK7 = new NativeArray<float4>(math.max(1, nSpheres), Allocator.TempJob);
                                    try
                                    {
                                        long t0 = Stopwatch.GetTimestamp();
                                        int nsK7 = 0;
                                        foreach (var x in inst) nsK7 += ChainSolver.GarmentSpheres(x.S, pv, 8, sphK7, nsK7);
                                        double msK7;
                                        if (variant == 3)
                                        {
                                            var gh = garments.Schedule(0.05f, sphK7.GetSubArray(0, nsK7));
                                            try
                                            {
                                                for (int q = 0; q < inst.Count; q++) dataK7[q] = ChainSolver.Data(inst[q].S, pv, colK7, null, 8, sceneTime, true);
                                                ChainSolver.ScheduleGroup(dataK7, inst.Count, gh).Complete();
                                            }
                                            finally { gh.Complete(); }
                                            msK7 = ElapsedK7(t0);
                                        }
                                        else
                                        {
                                            garments.Update(0.05f, sphK7.GetSubArray(0, nsK7));
                                            long t2 = Stopwatch.GetTimestamp();
                                            var handles = new NativeArray<Unity.Jobs.JobHandle>(inst.Count, Allocator.Temp);
                                            for (int q = 0; q < inst.Count; q++) handles[q] = ChainSolver.Schedule(inst[q].S, pv, colK7, null, 8, sceneTime);
                                            Unity.Jobs.JobHandle.CompleteAll(handles);
                                            handles.Dispose();
                                            msK7 = variant == 4 ? ElapsedK7(t0) : ElapsedK7(t2);
                                        }
                                        if (variant < 5) framesK7[variant].Add(msK7);
                                        else foreach (var x in inst) { testedK7 += x.S.Ints[13]; failK7 += x.S.Ints[14]; skipK7 += x.S.Ints[15]; }
                                    }
                                    finally { sphK7.Dispose(); }
                                    foreach (var o in owned) o.Dispose();
                                    owned.Clear();
                                }
                                for (int q = 0; q < 5; q++) roundsK7[q].Add(Med(framesK7[q]));
                            }
                        }
                        finally { colK7.Garments = null; colK7.Dispose(); Array.Clear(dataK7, 0, dataK7.Length); }
                        double v0 = Med(roundsK7[0]), v1 = Med(roundsK7[1]), v2 = Med(roundsK7[2]), v3 = Med(roundsK7[3]), v4 = Med(roundsK7[4]);
                        Measure($"K7 {fx.Name}: the garment contacts' split (frames alternating on one trajectory, 3 rounds of 10 frames a variant, the median): the chain jobs {F(v0, 4)} ms; the garment broadphase (run twice less once) {F(v1 - v0, 4)} ms; " +
                                $"without (4')'s skip {F(v2, 4)} ms, so the skip saves {F(v2 - v0, 4)} ms; the substeps' candidates (30 frames) {testedK7}, failing the sphere test {failK7} ({F(100.0 * failK7 / math.max(1, testedK7), 1)} %), skipped by (4') {skipK7} ({F(100.0 * skipK7 / math.max(1, testedK7), 1)} %) ({Load()})");
                        Measure($"K7 {fx.Name}: the garment surface and the chain jobs together: the runtime's form (the instances as one group job on the surface's handle) {F(v3, 4)} ms, the surface completed first and one job an instance {F(v4, 4)} ms: {F(v4 - v3, 4)} ms saved ({Load()})");
                    }
                    // the lead's 17:0x/17:3x comparison: the HS2 chain's turn of the riding segments' bones (rest < r) against the animated
                    // direction, dance_00 replayed twice from 0 (60 frames to settle, 60 recorded): the HS2 chains off (the animated pose),
                    // then on (the HS2 chain's); the port's turn of the same segments (0 under the riding rule) is IC8's line
                    if (fx.Name == "chain-rich")
                    {
                        current = "IC8";
                        var segs = new List<(Transform c, Transform p, string key)>();
                        foreach (var x in inst)
                            for (int pi = 0; pi < x.S.Count; pi++)
                            {
                                int pj = x.S.Parent[pi];
                                if (pj < 0 || !(x.S.Len[pi] < x.S.Radius[pi]) || x.S.Len[pi] < 1e-4f) continue;
                                if (!x.Tr[pi] || !x.Tr[pj]) continue;
                                segs.Add((x.Tr[pi], x.Tr[pj], x.Key));
                            }
                        List<float3[]> Record()
                        {
                            h.Ok(new { cmd = "chara.anime", key = k, group = 11, category = 5, no = 0, time = 0f, speed = 1f }, "dance_00");
                            h.Frames(60);
                            var l = new List<float3[]>();
                            for (int f = 0; f < 60; f++) { h.Frames(1); l.Add(segs.Select(sg => (float3)(sg.c.position - sg.p.position)).ToArray()); }
                            return l;
                        }
                        var off = Record();
                        var mine = db.Chains.Where(c => c.Foundation).ToList();
                        foreach (var c in mine) { c.Foundation = false; c.SetActive(db.WantActive(c)); }
                        List<float3[]> on;
                        try { on = Record(); }
                        finally { foreach (var c in mine) { c.Foundation = true; c.SetActive(db.WantActive(c)); } }
                        var hs2Turn = new List<float>();
                        for (int f = 0; f < off.Count; f++)
                            for (int q = 0; q < segs.Count; q++)
                            {
                                float3 a0 = off[f][q], a1 = on[f][q];
                                float la = math.length(a0), lb = math.length(a1);
                                if (la > 1e-6f && lb > 1e-6f) hs2Turn.Add(math.degrees(math.acos(math.clamp(math.dot(a0, a1) / (la * lb), -1f, 1f))));
                            }
                        Info($"IC8 {fx.Name}: the riding segments (rest < r) {segs.Count} in {string.Join(", ", segs.Select(x => x.key).Distinct())}: the HS2 chain's turn of their bones against the animated direction (deg) {PcDeg(hs2Turn)}; the port's (IC8's line) {PcDeg(portTurn)}");
                        current = "IT5";
                    }
                    // the lead's 19:4x: the HS2 chain as the reference on the same fixture and frames (Straight2's own chains): (R1) the speed
                    // relative to the anchor in the first 10 frames after the build (the chains enabled and reset at IT5's frame 0) and after a
                    // jump reset (ResetAll at frame 180); the anchors from a pass with the chains off over the same frames; (R2) Idle_00 at speed
                    // 0 after a reset: the largest per-frame move at frames 300 / 450 / 599 and whether it comes to rest; BR-Chan's vanilla back
                    // hair too (the lead's 19:4x: the reset kick R saw at a ragdoll snap; this fixture's jump reset is the reset at frame 180)
                    var hs2IdleMoves = new Dictionary<int, float>();
                    if (fx.Name == "chain-rich" || fx.Name == "BR-Chan")
                    {
                        current = "IJ0";
                        var hs2 = db.Chains.Where(c => c.Category + ":" + c.Kind + ":" + c.Slot == "Hair:0:-1").ToList();
                        List<Vector3> Pos(bool sim)
                        {
                            var l = new List<Vector3>();
                            foreach (var c in hs2)
                                for (int pi = 0; pi < c.ParticleCount; pi++)
                                {
                                    if (sim) { l.Add(c.Position(pi)); continue; }
                                    var t = c.ParticleTransform(pi);
                                    int pp = c.Parent(pi);
                                    l.Add(t ? t.position : (pp >= 0 && c.ParticleTransform(pp) ? c.ParticleTransform(pp).TransformPoint(c.EndOffset(pi)) : Vector3.zero));
                                }
                            return l;
                        }
                        var windows = new[] { (0, 10), (180, 190) };
                        Dictionary<int, List<Vector3>> Pass(bool on)
                        {
                            var rec = new Dictionary<int, List<Vector3>>();
                            h.Ok(new { cmd = "chara.anime", key = k, group = 11, category = 5, no = 0, time = 0f, speed = 1f }, "dance_00");
                            h.Frames(60);
                            for (int f = 0; f <= 190; f++)
                            {
                                if (on && (f == 0 || f == 180))
                                {
                                    foreach (var c in hs2) { if (f == 0) { c.Foundation = false; c.SetActive(db.WantActive(c)); } c.ResetAll(); }
                                }
                                h.Frames(1);
                                rec[f] = Pos(on);
                            }
                            return rec;
                        }
                        var anim = Pass(false);
                        Dictionary<int, List<Vector3>> sim;
                        try { sim = Pass(true); }
                        finally { foreach (var c in hs2) { c.Foundation = true; c.SetActive(db.WantActive(c)); } }
                        float relMax = 0f; string relAt = "-";
                        foreach (var (w0, w1) in windows)
                            for (int f = w0 + 1; f <= w1; f++)
                                for (int pi = 0; pi < sim[f].Count; pi++)
                                {
                                    float rv = ((sim[f][pi] - sim[f - 1][pi]) - (anim[f][pi] - anim[f - 1][pi])).magnitude / FieldDt;
                                    if (rv > relMax) { relMax = rv; relAt = $"frame {f} particle {pi}"; }
                                }
                        float otherMax = 0f; string otherAt = "-";
                        for (int f = 12; f < 180; f++)
                            for (int pi = 0; pi < sim[f].Count; pi++)
                            {
                                float rv = ((sim[f][pi] - sim[f - 1][pi]) - (anim[f][pi] - anim[f - 1][pi])).magnitude / FieldDt;
                                if (rv > otherMax) { otherMax = rv; otherAt = $"frame {f} particle {pi}"; }
                            }
                        Info($"IJ0 {fx.Name} (the HS2 reference, the lead's 21:0x): over the other frames (11-179) the largest {F(otherMax, 1)} units/s at {otherAt}");
                        Info($"IJ0 {fx.Name} (the HS2 reference, the lead's 19:4x R1): Straight2's HS2 chains ({hs2.Count} chains, {sim[0].Count} particles), the largest speed relative to the anchor in the first 10 frames after the build and after a jump reset {F(relMax, 1)} units/s at {relAt}");
                        // (R2) the HS2 chain at Idle_00 speed 0 after a reset
                        current = "IJ7";
                        h.Ok(new { cmd = "chara.anime", key = k, group = 19, category = 0, no = 0, time = 0f, speed = 0f }, "Idle_00 at speed 0");
                        h.Frames(30);
                        var moves = hs2IdleMoves;
                        int restAt = -1;
                        try
                        {
                            foreach (var c in hs2) { c.Foundation = false; c.SetActive(db.WantActive(c)); c.ResetAll(); }
                            var last = Pos(true);
                            int calm = 0;
                            for (int f = 0; f < 600; f++)
                            {
                                h.Frames(1);
                                var now = Pos(true);
                                float mv = 0f;
                                for (int pi = 0; pi < now.Count; pi++) mv = Mathf.Max(mv, (now[pi] - last[pi]).magnitude);
                                last = now;
                                if (f == 300 || f == 450 || f == 599) moves[f] = mv;
                                if (mv < 1e-5f) { if (++calm >= 30 && restAt < 0) restAt = f; } else calm = 0;
                            }
                        }
                        finally { foreach (var c in hs2) { c.Foundation = true; c.SetActive(db.WantActive(c)); } }
                        Info($"IJ7 {fx.Name} (the HS2 reference, the lead's 19:4x R2): Straight2's HS2 chains at Idle_00 speed 0 after a reset: {(restAt >= 0 ? "at rest (30 frames under 1e-5) from frame " + restAt : "never at rest in 600 frames")}; the largest per-frame move at frames 300 / 450 / 599: {string.Join(" / ", moves.OrderBy(x => x.Key).Select(x => F(x.Value, 6)))}");
                        current = "IT5";
                    }
                    // the lead's 19:1x: an idle pose (Idle_00 at speed 0) after a reset - which instances fall asleep, and on Straight2 at frames
                    // 300, 450 and 599 the particles that keep moving with the stages that move them (moves over 1e-5); IJ7 judges the sleep
                    if (fx.Name == "chain-rich")
                    {
                        current = "IJ7";
                        h.Ok(new { cmd = "chara.anime", key = k, group = 19, category = 0, no = 0, time = 0f, speed = 0f }, "Idle_00 at speed 0");
                        h.Frames(30);
                        foreach (var x in inst) { x.Pose(); x.S.Reset(); }
                        var asleepAt = Enumerable.Repeat(-1, inst.Count).ToArray();
                        int hq0 = inst.FindIndex(x => x.Key.StartsWith("Hair:0"));
                        var lastX = hq0 >= 0 ? inst[hq0].S.X.ToArray() : null;
                        var kernelMoves = new Dictionary<int, float>();
                        var idleTrace = new List<string>();
                        var colI = new ChainCollision { Garments = garments };
                        var prmI = ChainSettings.Defaults;
                        prmI.ElasticDepenetration = prm.ElasticDepenetration;
                        prmI.CollideBody = prm.CollideBody; prmI.CollideClothes = prm.CollideClothes;
                        int nSph = inst.Sum(x => ChainSolver.SimulatedCount(x.S));
                        float tI = sceneTime;
                        try
                        {
                            for (int f = 0; f < 600; f++)
                            {
                                h.Frames(1);
                                tI += FieldDt;
                                foreach (var x in inst) x.Pose();
                                var pn = PartsNow(cs, owned);
                                for (int fi = 0; fi < fields.Count; fi++) fields[fi].SetSkin(pn[fi].SkinMatrices);
                                GatherGarmentSkin();
                                var sph = new NativeArray<float4>(math.max(1, nSph), Allocator.TempJob);
                                int ns = 0;
                                foreach (var x in inst) ns += ChainSolver.GarmentSpheres(x.S, prmI, 8, sph, ns);
                                garments.Update(0.05f, sph.GetSubArray(0, ns));
                                sph.Dispose();
                                colI.Clear();
                                foreach (var fl in fields) colI.AddBody(fl);
                                bool tr = f == 300 || f == 450 || f == 599;
                                var hs = new NativeArray<Unity.Jobs.JobHandle>(inst.Count, Allocator.Temp);
                                for (int q = 0; q < inst.Count; q++)
                                {
                                    var pq = prmI;
                                    if (tr && inst[q].Key.StartsWith("Hair:0")) { pq.TraceAll = true; pq.TraceMin = 1e-5f; inst[q].S.EnableTrace(65536); }
                                    hs[q] = ChainSolver.Schedule(inst[q].S, pq, colI, null, 8, tI);
                                }
                                Unity.Jobs.JobHandle.CompleteAll(hs);
                                hs.Dispose();
                                for (int q = 0; q < inst.Count; q++) if (asleepAt[q] < 0 && inst[q].S.Asleep) asleepAt[q] = f;
                                if (hq0 >= 0)
                                {
                                    var xs = inst[hq0].S.X;
                                    float mv = 0f;
                                    for (int pi = 0; pi < xs.Length; pi++) mv = math.max(mv, math.distance(xs[pi], lastX[pi]));
                                    for (int pi = 0; pi < xs.Length; pi++) lastX[pi] = xs[pi];
                                    if (f == 300 || f == 450 || f == 599) kernelMoves[f] = mv;
                                }
                                if (tr) foreach (var x in inst) if (x.Key.StartsWith("Hair:0")) idleTrace.Add(IdleTraceText(x, f));
                                foreach (var o in owned) o.Dispose();
                                owned.Clear();
                            }
                        }
                        finally { colI.Garments = null; colI.Dispose(); }
                        string sleeps = string.Join("; ", inst.Select((x, q) => $"{x.Key} {(asleepAt[q] >= 0 ? "asleep at frame " + asleepAt[q] : "awake after 600")}"));
                        int hq = inst.FindIndex(x => x.Key.StartsWith("Hair:0"));
                        // the lead's 20:0x re-set (the HS2 chain itself never sleeps on this part): the largest per-frame move at frames 300 / 450 /
                        // 599 <= max(2 x the HS2 chain's at the same frames, 0.001); 'asleep within 10 s' printed
                        bool within = kernelMoves.Count == 3 && kernelMoves.All(kv => kv.Value <= math.max(2f * (hs2IdleMoves.TryGetValue(kv.Key, out var hv) ? hv : 0f), 0.001f));
                        string mvText = string.Join(" / ", kernelMoves.OrderBy(kv => kv.Key).Select(kv => $"{F(kv.Value, 6)} (HS2 {F(hs2IdleMoves.TryGetValue(kv.Key, out var hv2) ? hv2 : float.NaN, 6)})"));
                        Check($"IJ7 {fx.Name}: Straight2's largest per-frame move at Idle_00 speed 0 after a reset, frames 300 / 450 / 599, <= max(2 x the HS2 chain's, 0.001) (the lead's 20:0x bar; asleep within 10 s printed)", within, $"{mvText}; {sleeps}");
                        foreach (var t in idleTrace) Info($"IJ7t {fx.Name}: {t}");
                        current = "IT5";
                    }
                }
                finally { foreach (var x in inst) x.Dispose(); }
            }
            finally { foreach (var b in skinBuf.Values) b.Dispose(); }
        }
        finally
        {
            foreach (var d in owned) d.Dispose();
            foreach (var f in fields) f.Dispose();
            garments?.Dispose();
            garmentsB?.Dispose();
        }
    }

    /// <summary>The frame's output pass of one segment replayed stage by stage on copies of the state (X, the flags, the field nodes and
    /// caches): the child's and parent's positions and the segment's stretch after each round's length pass and contacts.</summary>
    static string TraceOutput(ChainState s, in ChainSettings prm, ChainCollision col, int pi, int pj)
    {
        var d = ChainSolver.Data(s, prm, col, null, 8, 0f);
        var x = new NativeArray<float3>(s.X, Allocator.Temp);
        var fl = new NativeArray<byte>(s.ChainFlags, Allocator.Temp);
        var fn = new NativeArray<int>(s.FieldNode, Allocator.Temp);
        var fc = new NativeArray<SkinnedQueryCache>(s.FieldCache, Allocator.Temp);
        var ints = new NativeArray<int>(s.Ints, Allocator.Temp);
        ints[10] = ints[10] - 1;   // the stamp the frame's output pass saw
        var sb = new StringBuilder();
        try
        {
            d.X = x; d.ChainFlags = fl; d.FieldNode = fn; d.FieldCache = fc; d.Ints = ints;
            string P3(float3 v) => $"({F(v.x, 3)}, {F(v.y, 3)}, {F(v.z, 3)})";
            string St() => $"child {P3(x[pi])} parent {P3(x[pj])} stretch {F(100 * math.abs(math.distance(x[pi], x[pj]) / s.Len[pi] - 1f), 2)} %";
            sb.Append($"start {St()}");
            for (int round = 0; round < 2; round++)
            {
                for (int i = 0; i < s.Count; i++) if (s.Parent[i] >= 0) d.Constraint(ChainKinds.Length, i);
                sb.Append($"; round {round + 1} length: {St()}");
                int c = 0, ins = 0;
                for (int i = 0; i < s.Count; i++) d.Contacts(i, ref c, ref ins);
                sb.Append($"; contacts: {St()} (child flags {fl[pi]}, parent flags {fl[pj]})");
            }
        }
        finally { x.Dispose(); fl.Dispose(); fn.Dispose(); fc.Dispose(); ints.Dispose(); }
        return sb.ToString();
    }

    /// <summary>The traced particle's records of a frame (ChainSettings.TraceParticle1): the frame's start, the stages whose move is over
    /// 0.05, the pushes over 0.05, the velocity at the frame's end.</summary>
    static string TraceText(ChainState s, int frame, int particle)
    {
        var sb = new StringBuilder($"frame {frame}:");
        int n = math.min(s.Ints[11], s.Trace.Length);
        float3 last = float3.zero; bool have = false; int shown = 0;
        for (int k = 0; k < n && shown < 24; k++)
        {
            float4 r = s.Trace[k];
            int tag = (int)r.w, sub = tag / 1000, st = tag % 1000;
            if (st == 1) { sb.Append($" start X {P3s(r.xyz)}"); last = r.xyz; have = true; continue; }
            if (st == 2) { sb.Append($" A {P3s(r.xyz)}"); continue; }
            if (st == 3) { sb.Append($" |v| {F(math.length(r.xyz), 1)};"); continue; }
            if (st == 10 || st == 20 || st == 30 || st == 40)
            {
                if (have && math.distance(r.xyz, last) > 0.05f) { sb.Append($" s{sub} {(st == 10 ? "predict" : st == 20 ? "shape" : st == 30 ? "lateral" : "contacts")} moved {F(math.distance(r.xyz, last), 3)} to {P3s(r.xyz)};"); shown++; }
                last = r.xyz; have = true; continue;
            }
            if (st >= 41 && st <= 50 && math.length(r.xyz) > 0.05f) { sb.Append($" s{sub} {(st == 50 ? "garment" : (st % 2 == 1 ? "field push" : "field move"))} {F(math.length(r.xyz), 3)} {P3s(r.xyz)};"); shown++; continue; }
            if (st == 90 && math.length(r.xyz) > 100f) { sb.Append($" s{sub} |v| {F(math.length(r.xyz), 1)};"); shown++; }
        }
        sb.Append($" end X {P3s(s.X[particle])}");
        return sb.ToString();
    }

    static string StageName(int st) => st switch
    {
        10 => "predict", 20 => "shape", 30 => "lateral", 40 => "contacts", 45 => "ride", 41 => "body push", 43 => "head push", 55 => "garment push",
        58 => "depenetration (p moved)", 90 => "speed", 95 => "output change", _ => "stage " + st,
    };

    /// <summary>A traced frame of one instance (ChainSettings.TraceAll): the frame's first records in order (where the energy starts), the
    /// largest record per stage, and the frame's fastest particle with its own records. detail false: the one-line summary only.</summary>
    static string TraceAllText(KernelInstance ki, int q, int frame, bool detail)
    {
        var s = ki.S;
        int n = math.min(s.Ints[11], math.min(s.Trace.Length, s.TraceWho.Length));
        if (n == 0) return "";
        int Depth(int i) { int d = 0; for (int j = i; j >= 0 && s.Parent[j] >= 0; j = s.Parent[j]) d++; return d; }
        string Who(int i) => $"#{i} (chain {s.ChainOf[i]}, depth {Depth(i)}, rest {F(s.Len[i], 3)}, r {F(s.Radius[i], 3)})";
        var best = new Dictionary<int, (float m, int k)>();
        int fastest = -1; float fv = 0f;
        for (int k = 0; k < n; k++)
        {
            float4 r = s.Trace[k];
            int st = (int)r.w % 1000;
            float m = math.length(r.xyz);
            if (!best.TryGetValue(st, out var b) || m > b.m) best[st] = (m, k);
            if (st == 90 && m > fv) { fv = m; fastest = s.TraceWho[k]; }
        }
        var sb = new StringBuilder($"{ki.Key} frame {frame}: {n} records; largest per stage: " +
                                   string.Join(", ", best.OrderBy(x => x.Key).Select(x => $"{StageName(x.Key)} {F(x.Value.m, 3)} at s{(int)s.Trace[x.Value.k].w / 1000} {Who(s.TraceWho[x.Value.k])}")));
        if (fastest >= 0) sb.Append($"; fastest at the end {Who(fastest)} {F(fv, 1)} units/s");
        if (!detail) return sb.ToString();
        sb.Append("; first records:");
        for (int k = 0; k < math.min(n, 20); k++)
        {
            float4 r = s.Trace[k];
            sb.Append($" [s{(int)r.w / 1000} {StageName((int)r.w % 1000)} {Who(s.TraceWho[k])} {F(math.length(r.xyz), 3)}]");
        }
        if (fastest >= 0)
        {
            sb.Append($"; the fastest's records:");
            int shown = 0;
            for (int k = 0; k < n && shown < 24; k++)
            {
                if (s.TraceWho[k] != fastest) continue;
                float4 r = s.Trace[k];
                sb.Append($" [s{(int)r.w / 1000} {StageName((int)r.w % 1000)} {F(math.length(r.xyz), 3)}]");
                shown++;
            }
            int pj = s.Parent[fastest];
            if (pj >= 0)
            {
                sb.Append($"; its parent's {Who(pj)}:");
                shown = 0;
                for (int k = 0; k < n && shown < 16; k++)
                {
                    if (s.TraceWho[k] != pj) continue;
                    float4 r = s.Trace[k];
                    sb.Append($" [s{(int)r.w / 1000} {StageName((int)r.w % 1000)} {F(math.length(r.xyz), 3)}]");
                    shown++;
                }
            }
        }
        return sb.ToString();
    }

    /// <summary>The energy trace (-energyTrace): per substep of the frame, for the chain of the frame's fastest particle and for chain 13
    /// (Straight2's #187), the sum over its particles of (stage move / h)^2 per stage and of |v|^2 at the substep's end.</summary>
    static string EnergyText(KernelInstance ki, int frame)
    {
        var s = ki.S;
        int n = math.min(s.Ints[11], math.min(s.Trace.Length, s.TraceWho.Length));
        float h = 1f / 480f;
        int fastest = -1; float fv = 0f;
        for (int k = 0; k < n; k++) if ((int)s.Trace[k].w % 1000 == 91) { float m = math.lengthsq(s.Trace[k].xyz); if (m > fv) { fv = m; fastest = s.TraceWho[k]; } }
        var sb = new StringBuilder($"{ki.Key} frame {frame} energy ({n} records):");
        foreach (int chain in new[] { fastest >= 0 ? s.ChainOf[fastest] : -1, 13 }.Distinct())
        {
            if (chain < 0 || chain >= s.ChainCount) continue;
            sb.Append($" [chain {chain}");
            var stages = new[] { 10, 20, 30, 40, 45, 58, 91 };
            for (int sub = 1; sub <= 8; sub++)
            {
                var sum = new Dictionary<int, double>();
                for (int k = 0; k < n; k++)
                {
                    int tag = (int)s.Trace[k].w, st = tag % 1000, ss = tag / 1000;
                    if (ss != sub || s.ChainOf[s.TraceWho[k]] != chain) continue;
                    double e = st == 91 ? math.lengthsq(s.Trace[k].xyz) : math.lengthsq(s.Trace[k].xyz) / (h * h);
                    sum[st] = (sum.TryGetValue(st, out var o) ? o : 0) + e;
                }
                sb.Append($"; s{sub} " + string.Join(" ", stages.Where(sum.ContainsKey).Select(st => $"{StageName(st == 91 ? 90 : st).Replace(" ", "_")}{(st == 91 ? "_end" : "")} {sum[st]:0}")));
            }
            sb.Append("]");
        }
        return sb.ToString();
    }

    /// <summary>An idle frame's trace of one instance: the particles with the largest total move over the frame and, per particle, the stage
    /// that moved it most (moves over ChainSettings.TraceMin).</summary>
    static string IdleTraceText(KernelInstance ki, int frame)
    {
        var s = ki.S;
        int n = math.min(s.Ints[11], math.min(s.Trace.Length, s.TraceWho.Length));
        var total = new Dictionary<int, float>();
        var byStage = new Dictionary<(int p, int st), float>();
        for (int k = 0; k < n; k++)
        {
            int st = (int)s.Trace[k].w % 1000;
            if (st == 90 || st == 95) continue;
            int p = s.TraceWho[k];
            float m = math.length(s.Trace[k].xyz);
            total[p] = (total.TryGetValue(p, out var t) ? t : 0f) + m;
            byStage[(p, st)] = (byStage.TryGetValue((p, st), out var b) ? b : 0f) + m;
        }
        int Depth(int i) { int d = 0; for (int j = i; j >= 0 && s.Parent[j] >= 0; j = s.Parent[j]) d++; return d; }
        var top = total.OrderByDescending(x => x.Value).Take(10).ToList();
        var sb = new StringBuilder($"{ki.Key} idle frame {frame}: {n} records over 1e-5, {total.Count} particles moving; asleep {s.Asleep}; the most moved:");
        foreach (var (p, sum) in top)
        {
            var stg = byStage.Where(x => x.Key.p == p).OrderByDescending(x => x.Value).Take(3).Select(x => $"{StageName(x.Key.st)} {F(x.Value, 6)}");
            sb.Append($" [#{p} chain {s.ChainOf[p]} depth {Depth(p)} rest {F(s.Len[p], 3)}: {F(sum, 6)} = {string.Join(", ", stg)}]");
        }
        return sb.ToString();
    }

    static string PcDeg(List<float> l)
    {
        if (l.Count == 0) return "-";
        var o = l.OrderBy(v => v).ToList();
        return $"p50 {F(Q(o, 0.5), 3)}, p99 {F(Q(o, 0.99), 3)}, max {F(o[o.Count - 1], 3)} of {o.Count} segment-frames";
    }

    static string P3s(float3 v) => $"({F(v.x, 3)}, {F(v.y, 3)}, {F(v.z, 3)})";

    /// <summary>K3's point reach (the comparison of the time rows): the anchor's move counted twice, the largest over the particles.</summary>
    static float K3Reach(ChainState s, in ChainSettings prm, int substeps)
    {
        float h = prm.StepDt / math.max(1, prm.Substeps);
        float reach = 0f;
        for (int i = 0; i < s.Count; i++)
        {
            int c = s.ChainOf[i];
            var rv = s.Roots[c];
            if (s.Parent[i] < 0 || rv.Mode != ChainModes.Simulate) continue;
            var p = s.Params[i];
            float r = math.max(prm.MinRadius, p.Radius * rv.ObjScale * math.max(0f, p.RadiusScale));
            float mu = math.min(1f, math.max(0f, p.Inert * p.InertiaScale));
            float travel = 2f * math.distance(s.A[i], s.A0[i]) + math.length(s.V[i]) * math.max(0, substeps) * h + mu * math.distance(s.Owner[c], s.Owner0[c]) + 0.02f;
            reach = math.max(reach, math.max(r + prm.GarmentGap, prm.GarmentDeep) + travel);
        }
        return reach;
    }

    /// <summary>A part's HS2 chains as one kernel instance: particles in the chains' order, the bones' pose read each frame.</summary>
    sealed class KernelInstance : IDisposable
    {
        public ChainState S;
        public string Key;
        public readonly List<Transform> Tr = new List<Transform>();
        public readonly List<int> TipParent = new List<int>();
        public readonly List<Vector3> TipOffset = new List<Vector3>();
        public readonly List<Transform> Owners = new List<Transform>();

        public void Pose()
        {
            for (int i = 0; i < S.Count; i++)
            {
                var t = Tr[i];
                if (t) { S.A[i] = t.position; S.Rot[i] = t.rotation; }
                else
                {
                    var pt = Tr[TipParent[i]];
                    S.A[i] = pt ? (float3)pt.TransformPoint(TipOffset[i]) : float3.zero;
                    S.Rot[i] = pt ? (quaternion)pt.rotation : quaternion.identity;
                }
            }
            for (int c = 0; c < S.ChainCount; c++) S.Owner[c] = Owners[c] ? (float3)Owners[c].position : S.A[S.ChainStart[c]];
        }

        public void Dispose() => S?.Dispose();
    }

    static List<KernelInstance> KernelInstances(DynamicBoneStage db)
    {
        var l = new List<KernelInstance>();
        if (db == null) return l;
        var groups = db.Chains.Where(c => c.Active && c.ParticleCount >= 2).GroupBy(c => c.Category + ":" + c.Kind + ":" + c.Slot).ToList();
        foreach (var g in groups)
        {
            var ki = new KernelInstance { Key = g.Key };
            var parent = new List<int>();
            var prm = new List<ChainParams>();
            var roots = new List<ChainRootValues>();
            foreach (var c in g)
            {
                int off = parent.Count;
                for (int i = 0; i < c.ParticleCount; i++)
                {
                    int p = c.Parent(i);
                    parent.Add(p < 0 ? -1 : p + off);
                    ki.Tr.Add(c.ParticleTransform(i));
                    ki.TipParent.Add(p < 0 ? -1 : p + off);
                    ki.TipOffset.Add(c.EndOffset(i));
                    var pp = ChainParams.Of(c.Damping(i), c.Elasticity(i), c.Stiffness(i), c.Inert(i), c.Radius(i));
                    pp.Weight = c.Weight;
                    prm.Add(pp);
                }
                var root = c.Root;
                float3 grav = c.Source.m_Gravity, force = c.Source.m_Force;
                roots.Add(ChainRootValues.Of(grav, force, root ? (float3)root.InverseTransformDirection(c.Source.m_Gravity) : grav, c.ObjScale));
                ki.Owners.Add(c.Owner);
            }
            ki.S = new ChainState(parent);
            for (int i = 0; i < prm.Count; i++) ki.S.Params[i] = prm[i];
            for (int c = 0; c < roots.Count; c++) ki.S.Roots[c] = roots[c];
            ki.S.ValuesChanged();
            l.Add(ki);
            // the HS2 chains of the part off: their bones stay as the pose sources leave them
            foreach (var c in g) { c.Foundation = true; c.SetActive(db.WantActive(c)); }
        }
        return l;
    }

    static void Moment(ClothChara cs, CharaRealization r, DynamicBoneStage db, List<SkinnedField> fields, FieldTally at, List<double> tCold, List<double> tWarm)
    {
        // the chain points
        var pts = new List<float3>();
        if (db != null)
            foreach (var c in db.Chains)
            {
                if (!c.Active) continue;
                for (int i = 1; i < c.ParticleCount; i++)
                {
                    int p = c.Parent(i);
                    if (p < 0) continue;
                    pts.Add(c.Position(i)); pts.Add(0.5f * (float3)(c.Position(i) + c.Position(p)));
                }
            }
        var owned = new List<IDisposable>();
        try
        {
            var parts = PartsNow(cs, owned);
            using (var posed = BodyField.Bake(parts, 0.05f, keepMesh: true))
            {
                for (int i = 0; i < fields.Count; i++) fields[i].SetSkin(parts[i].SkinMatrices);
                // the probe set
                var probes = new List<float3>();
                var truth = new List<float>();
                var mv = posed.Mesh.Vertices;
                for (int i = 0; i < mv.Length; i += 3)
                {
                    float3 v = mv[i];
                    bool near = false;
                    foreach (var p in pts) if (math.distancesq(p, v) < 0.09f) { near = true; break; }
                    if (!near) continue;
                    if (!posed.Sample(v, out _, out float3 g0)) continue;
                    float gl = math.length(g0);
                    if (gl < 0.5f) continue;
                    float3 nrm = g0 / gl;
                    foreach (float off in new[] { -0.05f, -0.025f, 0f, 0.025f, 0.05f, 0.1f })
                    {
                        float3 q = v + nrm * off;
                        if (!posed.Sample(q, out float dq, out _)) continue;
                        probes.Add(q); truth.Add(dq);
                    }
                }
                if (probes.Count == 0) return;
                int n = probes.Count;
                var x = new NativeArray<float3>(probes.ToArray(), Allocator.TempJob);
                var nodes = new NativeArray<int>(n, Allocator.TempJob);
                var d = new NativeArray<float>(n, Allocator.TempJob);
                var nn = new NativeArray<float3>(n, Allocator.TempJob);
                var mm = new NativeArray<float3>(n, Allocator.TempJob);
                var ok = new NativeArray<byte>(n, Allocator.TempJob);
                var dBest = new float[n]; var answered = new bool[n];
                var dWarmBest = new float[n];
                for (int i = 0; i < n; i++) { dBest[i] = float.MaxValue; dWarmBest[i] = float.MaxValue; }
                try
                {
                    for (int f = 0; f < fields.Count; f++)
                    {
                        for (int i = 0; i < n; i++) nodes[i] = -1;
                        long t0 = Stopwatch.GetTimestamp();
                        fields[f].Query(x, nodes, d, nn, mm, ok, oneThread: true);
                        tCold.Add((Stopwatch.GetTimestamp() - t0) * 1e6 / Stopwatch.Frequency / n);
                        for (int i = 0; i < n; i++) if (ok[i] != 0) { answered[i] = true; dBest[i] = math.min(dBest[i], d[i]); }
                        // warm: again from the nodes the cold queries fell in
                        t0 = Stopwatch.GetTimestamp();
                        fields[f].Query(x, nodes, d, nn, mm, ok, oneThread: true);
                        tWarm.Add((Stopwatch.GetTimestamp() - t0) * 1e6 / Stopwatch.Frequency / n);
                        for (int i = 0; i < n; i++) if (ok[i] != 0) dWarmBest[i] = math.min(dWarmBest[i], d[i]);
                    }
                }
                finally { x.Dispose(); nodes.Dispose(); d.Dispose(); nn.Dispose(); mm.Dispose(); ok.Dispose(); }
                // the nearest-vertex form per renderer
                var grids = parts.Select(p => new VertexGrid(RawPosed(p))).ToList();
                var fit = ClothBodyFit.Make(r);
                for (int i = 0; i < n; i++)
                {
                    at.N++;
                    float dt = truth[i];
                    float ds = answered[i] ? dBest[i] : posed.Band;
                    if (answered[i]) at.Answered++;
                    at.WarmN++;
                    if ((answered[i] ? dWarmBest[i] : posed.Band) == ds) at.WarmSame++;
                    if (dt < -BodyTol)
                    {
                        at.InTrue++; if (ds < 0f) at.InCaught++;
                        at.FitInTrue++; if (fit != null && fit.Inside(probes[i]) != null) at.FitInCaught++;
                    }
                    if (dt > BodyTol) { at.OutTrue++; if (ds < 0f) at.OutCalledIn++; }
                    if (math.abs(dt) < 0.1f) at.Err.Add(math.abs(ds - dt));
                    // IC2
                    float dv = float.MaxValue, dvm = float.MaxValue;
                    bool vAns = false;
                    for (int f = 0; f < fields.Count; f++)
                        if (VertexForm(fields[f], parts[f], grids[f], probes[i], out float w, out float wm)) { vAns = true; if (w < dv) { dv = w; dvm = wm; } }
                    if (vAns)
                    {
                        if (dt < -BodyTol) { at.VInTrue++; if (dv < 0f) at.VInCaught++; }
                        if (dt > BodyTol) { at.VOutTrue++; if (dv < 0f) at.VOutCalledIn++; }
                    }
                    if (vAns && answered[i])
                    {
                        at.AgreeN++;
                        if ((dv < 0f) == (ds < 0f)) at.Agree++;
                        if (math.abs(dt) > BodyTol) { at.AgreeBandN++; if ((dv < 0f) == (ds < 0f)) at.AgreeBand++; }
                        at.Ic2Diff.Add(math.abs(dv - ds));
                        at.Ic2MeshDiff.Add(math.abs(dvm - dv));
                    }
                }
            }
        }
        finally { foreach (var o in owned) o.Dispose(); }
    }
}
