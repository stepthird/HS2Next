// The body masks of a character's cloth block (7.2): three switches, upper, lower and bra, each game (the assembler's values stand), off (the gates 0)
// or coverage (the mask texture replaced by one made from where the draped cloth still covers the skin). A character whose block has no `masks`
// member has no object of this class and runs today's code: nothing is made, no property is written.
//   upper    the body's _AlphaMask (from the top), gates _alpha_a / _alpha_b: off sets both to 0 on the body; coverage swaps the texture
//   lower    the body's _AlphaMask2 (the lower mask), gate _alpha_d: off sets it to 0 on the body, the inner top, the inner bottom and the pantyhose;
//            coverage swaps the body's texture (the inner garments act as game)
//   bra      the bra's _AlphaMask, gates _alpha_a / _alpha_b: off sets both to 0; coverage swaps the texture
// Each value this class overrides is the game's until it overrides it: the game's value is kept and written back when the switch leaves the
// state, and taken again whenever the game's mask writers write (the hook Reapply, one call at the end of each writer); then the overrides are
// written again. Coverage: per vertex of the masked mesh (the body for upper and lower, the bra for bra), skinned now, covered when the source
// garment's triangles as drawn now (its cloth instances' drapes, its other renderers) lie within cloth.coverReach; the reveal is the uncovered
// vertices grown by one ring. Only with a graphics device the texture is made: the game's mask read back once per texture object (an 8-bit
// linear target), the masked mesh's triangles rastered in its UV set, a revealed texel shows the skin (R and G for upper and bra, R for lower,
// the max with the game's), grown by two texels. Without a device coverage acts as game (cloth.coverageUnavailable once per character).
// 7.3a: where the tear look can cut a source garment (its fray band, its small holes), the body is revealed under it: in
// coverage the covered test gains the look's clause (the closest source point's look distance at least the row's reach); with the switch at game a revealed
// copy of the game's texture is made by the clause alone. A character whose source garments draw no look runs 7.2's code to the bit. Shot holes (the light
// path, the lead's 20:44 ruling): a change of the look alone while a shot's reveal is held back is left to that reveal, and a row the look made narrowly
// (ClothLook.FollowHoles) brings the masks along at the reveal, so a hit's frame computes no coverage.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HS2Next.Scenes.Runtime
{
    public sealed class ClothMasks : IDisposable
    {
        // ------------------------------------------------------------ the hook

        static readonly ConditionalWeakTable<GameObject, ClothMasks> byRoot = new ConditionalWeakTable<GameObject, ClothMasks>();
        /// <summary>Mask properties this class wrote (gates and textures written back included), since the process started.</summary>
        public static long PropertyWrites { get; private set; }
        /// <summary>Of them, texture sets.</summary>
        public static long TextureSets { get; private set; }
        /// <summary>(7.3a) Coverages computed with the tear look's clause (CoveredLook), since the process started (tests: QI8 reads that 7.2's path ran).</summary>
        public static long LookCoverages { get; private set; }
        /// <summary>Coverage textures this class owns now.</summary>
        public static int OwnedTextures { get; private set; }

        /// <summary>
        /// The hook (one call where the game's mask writers end: the masks unit and ApplyClothesMasks): a character with masks takes the game's values
        /// just written as its game values and writes its overrides again. A character without masks: nothing (no lookup beyond the table).
        /// </summary>
        public static void Reapply(GameObject charaRoot)
        {
            ClothLook.Reapply(charaRoot);   // 7.3a: the look's marks on the material copies the writers replaced (nothing for a character without a look)
            if (!charaRoot || !byRoot.TryGetValue(charaRoot, out var m)) return;
            m.AfterGameWrite();
        }

        // ------------------------------------------------------------ one character

        readonly ClothChara c;
        GameObject root;
        string upper = ClothMaskSet.Game, lower = ClothMaskSet.Game, bra = ClothMaskSet.Game;
        readonly Dictionary<(Material m, string p), float> gameF = new Dictionary<(Material, string), float>();
        readonly Dictionary<(Material m, string p), Texture> gameT = new Dictionary<(Material, string), Texture>();
        readonly Dictionary<Texture, byte[]> readback = new Dictionary<Texture, byte[]>();
        Texture2D texUpper, texLower, texBra;
        bool suspended, warned;
        // 7.3a: a source garment (top or bottom) draws the tear look: the game column reveals by the look's clause (11.2)
        bool lookOn;
        public readonly DrapeCoverage Coverage = new DrapeCoverage();
        /// <summary>The last coverage's milliseconds (vertices, raster, upload) and the first readback's (DW8).</summary>
        public double LastMs, ReadbackMs;

        ClothMasks(ClothChara c) { this.c = c; }

        /// <summary>The masks object of a character whose block's masks act (not every switch game); null when they all act as game and nothing is held.</summary>
        internal static ClothMasks Sync(ClothChara c, ClothMasks m, CharaCloth block)
        {
            var set = block?.Masks;
            bool any = set != null && !set.ActsAsGame;
            bool look = c.Look != null && (c.Look.CutsKind(0) || c.Look.CutsKind(1));
            if (!any && !look) { m?.Dispose(); return null; }
            if (m != null && m.root != c.R?.Root) { m.Dispose(); m = null; }
            m ??= new ClothMasks(c);
            m.Bind();
            m.Set(set?.AppliedUpper ?? ClothMaskSet.Game, set?.AppliedLower ?? ClothMaskSet.Game, set?.AppliedBra ?? ClothMaskSet.Game, look);
            return m;
        }

        void Bind()
        {
            var r = c.R?.Root;
            if (root == r) return;
            if (root) byRoot.Remove(root);
            root = r;
            if (root) { byRoot.Remove(root); byRoot.Add(root, this); }
        }

        void Set(string u, string l, string b, bool look)
        {
            bool coverageWanted = u == ClothMaskSet.Coverage || l == ClothMaskSet.Coverage || b == ClothMaskSet.Coverage;
            bool changed = u != upper || l != lower || b != bra || look != lookOn;
            // 7.3a (the shot rule): a change of the look alone while the look holds a shot's reveal back is left to that reveal (a row made by a shot waits)
            bool lookOnlyHeld = u == upper && l == lower && b == bra && look != lookOn && c.Look != null && c.Look.ShotRevealPending;
            upper = u; lower = l; bra = b;
            lookOn = look;
            if (changed && (coverageWanted || look) && !lookOnlyHeld) c.CoverageDirty = true;
            if (!coverageWanted && !look) DropTextures();
            Write();
        }

        public void Suspend()
        {
            if (suspended) return;
            suspended = true;
            RestoreAll();
        }

        public void Resume()
        {
            if (!suspended) return;
            suspended = false;
            Write();
        }

        /// <summary>The game's writers wrote: their values are the game's now; the overrides go on top again.</summary>
        void AfterGameWrite()
        {
            if (suspended) return;
            foreach (var k in new List<(Material, string)>(gameF.Keys)) if (k.Item1) gameF[k] = k.Item1.GetFloat(k.Item2);
            foreach (var k in new List<(Material, string)>(gameT.Keys))
            {
                if (!k.Item1) continue;
                var t = k.Item1.GetTexture(k.Item2);
                if (!IsOwn(t)) gameT[k] = t;
            }
            // a state change hides or shows a source garment: the coverage follows
            if (upper == ClothMaskSet.Coverage || lower == ClothMaskSet.Coverage || bra == ClothMaskSet.Coverage || lookOn) c.CoverageDirty = true;
            Write();
        }

        bool IsOwn(Texture t) => t && (t == texUpper || t == texLower || t == texBra);

        /// <summary>The coverage texture of a switch (upper, lower, bra) now; null when none is made.</summary>
        public Texture2D TextureOf(string name) => name == ClothMaskSet.UpperName ? texUpper : name == ClothMaskSet.LowerName ? texLower : name == ClothMaskSet.BraName ? texBra : null;

        /// <summary>The game's mask texture a switch's coverage was made from (the value the game wrote), and its RGBA8 bytes as read back; null when none.</summary>
        public Texture GameTextureOf(string name)
        {
            string prop = name == ClothMaskSet.LowerName ? "_AlphaMask2" : "_AlphaMask";
            var mats = Of(Targets(), name == ClothMaskSet.BraName ? "mask_braA" : "body");
            foreach (var m in mats)
            {
                if (!m || !m.HasProperty(prop)) continue;
                var t = gameT.TryGetValue((m, prop), out var g) ? g : m.GetTexture(prop);
                return IsOwn(t) ? null : t;
            }
            return null;
        }

        /// <summary>A game mask texture's bytes as the coverage read them (cached per texture object; entries of textures no target uses any more are dropped at
        /// each refresh); null when not read.</summary>
        public byte[] GameBytes(Texture t) => t && readback.TryGetValue(t, out var b) ? b : null;

        List<(string target, Material[] mats)> Targets() => c.R?.Assembler?.ClothesMaskTargets() ?? new List<(string, Material[])>();

        static Material[] Of(List<(string target, Material[] mats)> t, string name)
        {
            foreach (var x in t) if (x.target == name) return x.mats;
            return Array.Empty<Material>();
        }

        /// <summary>The overrides written (each game value kept first); every value no switch overrides any more written back.</summary>
        void Write()
        {
            if (suspended) return;
            var t = Targets();
            var wantF = new Dictionary<(Material, string), float>();
            var wantT = new Dictionary<(Material, string), Texture>();
            var body = Of(t, "body");
            var braM = Of(t, "mask_braA");
            if (upper == ClothMaskSet.Off) foreach (var m in body) { F(wantF, m, "_alpha_a", 0f); F(wantF, m, "_alpha_b", 0f); }
            if (upper != ClothMaskSet.Off && texUpper) foreach (var m in body) T(wantT, m, "_AlphaMask", texUpper);
            if (bra == ClothMaskSet.Off) foreach (var m in braM) { F(wantF, m, "_alpha_a", 0f); F(wantF, m, "_alpha_b", 0f); }
            if (bra != ClothMaskSet.Off && texBra) foreach (var m in braM) T(wantT, m, "_AlphaMask", texBra);
            if (lower == ClothMaskSet.Off)
                foreach (var name in new[] { "body", "mask_innerTB", "mask_innerB", "mask_panst" })
                    foreach (var m in Of(t, name)) F(wantF, m, "_alpha_d", 0f);
            if (lower != ClothMaskSet.Off && texLower) foreach (var m in body) T(wantT, m, "_AlphaMask2", texLower);
            // back to the game where no switch overrides any more
            foreach (var k in new List<(Material, string)>(gameF.Keys))
                if (!wantF.ContainsKey(k)) { if (k.Item1) { k.Item1.SetFloat(k.Item2, gameF[k]); PropertyWrites++; } gameF.Remove(k); }
            foreach (var k in new List<(Material, string)>(gameT.Keys))
                if (!wantT.ContainsKey(k)) { if (k.Item1) { k.Item1.SetTexture(k.Item2, gameT[k]); PropertyWrites++; TextureSets++; } gameT.Remove(k); }
            foreach (var kv in wantF)
            {
                var (m, p) = kv.Key;
                if (!gameF.ContainsKey(kv.Key)) gameF[kv.Key] = m.GetFloat(p);
                if (m.GetFloat(p) != kv.Value) { m.SetFloat(p, kv.Value); PropertyWrites++; }
            }
            foreach (var kv in wantT)
            {
                var (m, p) = kv.Key;
                if (!gameT.ContainsKey(kv.Key)) gameT[kv.Key] = m.GetTexture(p);
                if (m.GetTexture(p) != kv.Value) { m.SetTexture(p, kv.Value); PropertyWrites++; TextureSets++; }
            }
        }

        static void F(Dictionary<(Material, string), float> d, Material m, string p, float v) { if (m && m.HasProperty(p)) d[(m, p)] = v; }
        static void T(Dictionary<(Material, string), Texture> d, Material m, string p, Texture v) { if (m && m.HasProperty(p)) d[(m, p)] = v; }

        void RestoreAll()
        {
            foreach (var kv in gameF) if (kv.Key.m) { kv.Key.m.SetFloat(kv.Key.p, kv.Value); PropertyWrites++; }
            foreach (var kv in gameT) if (kv.Key.m) { kv.Key.m.SetTexture(kv.Key.p, kv.Value); PropertyWrites++; TextureSets++; }
            gameF.Clear();
            gameT.Clear();
        }

        void DropTextures()
        {
            foreach (var t in new[] { texUpper, texLower, texBra }) if (t) { Object.DestroyImmediate(t); OwnedTextures--; }
            texUpper = texLower = texBra = null;
        }

        /// <summary>Every override written back to the game's values, the textures destroyed, the hook unbound.</summary>
        public void Dispose()
        {
            RestoreAll();
            DropTextures();
            readback.Clear();
            if (root) byRoot.Remove(root);
            root = null;
        }

        // ------------------------------------------------------------ coverage

        /// <summary>The coverage of the three switches from the drapes and the pose now; with a graphics device the textures made; the overrides written.</summary>
        public void Refresh()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            LookRevealed = 0;
            var r = c.R;
            var ctx = r?.Context;
            Coverage.Upper = Row(upper);
            Coverage.Lower = Row(lower);
            Coverage.Bra = Row(bra);
            if (ctx == null || suspended) return;
            bool device = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            var x = ctx.Edit;
            int lowerFrom = x != null ? x.MaskLowerType : -1;
            if (upper == ClothMaskSet.Coverage) texUpper = Compute(Coverage.Upper, ctx.BodyRenderer, 0, "_AlphaMask", Of(Targets(), "body"), false, device, texUpper);
            else texUpper = LookColumn(upper, Coverage.Upper, ctx.BodyRenderer, 0, "_AlphaMask", Of(Targets(), "body"), false, device, texUpper);
            var braR = x?.MaskRenderers != null && x.MaskRenderers.Length > 0 ? x.MaskRenderers[0] as SkinnedMeshRenderer : null;
            if (bra == ClothMaskSet.Coverage) texBra = Compute(Coverage.Bra, braR, 0, "_AlphaMask", Of(Targets(), "mask_braA"), false, device, texBra);
            else texBra = LookColumn(bra, Coverage.Bra, braR, 0, "_AlphaMask", Of(Targets(), "mask_braA"), false, device, texBra);
            if (lower == ClothMaskSet.Coverage) texLower = Compute(Coverage.Lower, ctx.BodyRenderer, lowerFrom, "_AlphaMask2", Of(Targets(), "body"), true, device, texLower);
            else texLower = LookColumn(lower, Coverage.Lower, ctx.BodyRenderer, lowerFrom, "_AlphaMask2", Of(Targets(), "body"), true, device, texLower);
            bool lookWanted = lookOn && (upper == ClothMaskSet.Game || lower == ClothMaskSet.Game || bra == ClothMaskSet.Game);
            if (!device && (upper == ClothMaskSet.Coverage || lower == ClothMaskSet.Coverage || bra == ClothMaskSet.Coverage || lookWanted) && !warned)
            {
                warned = true;
                c.Part.Runtime?.ReportOnce(FindingSeverity.Info, DrapeFindings.CoverageUnavailable, c.NodeId, "coverage needs the graphics device; the game's mask is used");
            }
            LastMs = sw.Elapsed.TotalMilliseconds;
            Write();
            PruneReadback();
        }

        /// <summary>The read-back bytes kept only for the textures a target material uses as its game mask now (the game value under an override).</summary>
        void PruneReadback()
        {
            if (readback.Count == 0) return;
            var t = Targets();
            var used = new HashSet<Texture>();
            foreach (var (name, prop) in new[] { ("body", "_AlphaMask"), ("body", "_AlphaMask2"), ("mask_braA", "_AlphaMask") })
                foreach (var m in Of(t, name))
                {
                    if (!m || !m.HasProperty(prop)) continue;
                    var g = gameT.TryGetValue((m, prop), out var v) ? v : m.GetTexture(prop);
                    if (g && !IsOwn(g)) used.Add(g);
                }
            foreach (var k in new List<Texture>(readback.Keys))
                if (!k || !used.Contains(k)) readback.Remove(k);
        }

        static DrapeCoverageRow Row(string state) => new DrapeCoverageRow { State = state };

        /// <summary>
        /// One switch's coverage: the masked renderer's vertices skinned now against the source garment (clothes kind <paramref name="sourceKind"/>: 0 top, 1
        /// bottom) as drawn now. Without a draped cloth instance of the source the switch acts as game (state game, numbers 0); without a device unavailable.
        /// Returns the switch's texture (a new one, the old one destroyed) or null.
        /// </summary>
        Texture2D Compute(DrapeCoverageRow row, SkinnedMeshRenderer masked, int sourceKind, string prop, Material[] mats, bool lowerRule, bool device, Texture2D old, bool lookOnly = false)
        {
            if (old) { Object.DestroyImmediate(old); OwnedTextures--; }
            if (!masked || !masked.sharedMesh || !masked.sharedMesh.isReadable || sourceKind < 0) { row.State = ClothMaskSet.Game; return null; }
            bool cuts = c.Look != null && c.Look.CutsKind(sourceKind);
            var lk = cuts ? new LookInputs() : null;
            var src = SourceTriangles(sourceKind, out bool draped, lk, lookOnly);
            if (!draped && !lookOnly)
            {
                // 7.2: without a draped instance the switch acts as game; a source garment with a look still reveals by the clause (11.2's game column)
                row.State = ClothMaskSet.Game;
                if (!cuts) return null;
                lookOnly = true;
                lk = new LookInputs();
                src = SourceTriangles(sourceKind, out draped, lk, true);
            }
            if (lookOnly && (lk == null || lk.Rows == 0)) { row.State = ClothMaskSet.Game; return null; }
            var mesh = masked.sharedMesh;
            var world = ClothReference.Skinned(masked, mesh).Positions;
            int nv = world.Length;
            var mv = new NativeArray<float3>(nv, Allocator.TempJob);
            var mi = new NativeArray<int>(mesh.triangles, Allocator.TempJob);
            var sv = new NativeArray<float3>(src.positions.Count, Allocator.TempJob);
            var si = new NativeArray<int>(src.indices.ToArray(), Allocator.TempJob);
            var covered = new NativeArray<byte>(nv, Allocator.TempJob);
            var reveal = new NativeArray<byte>(nv, Allocator.TempJob);
            try
            {
                for (int i = 0; i < nv; i++) mv[i] = world[i];
                for (int i = 0; i < src.positions.Count; i++) sv[i] = src.positions[i];
                ClothCoverageStats st;
                if (lk == null || lk.Rows == 0) st = ClothCoverage.Covered(mv, mi, sv, si, ClothPart.CoverReach, covered, reveal);
                else
                {
                    var la = new NativeArray<float4>(lk.Look.ToArray(), Allocator.TempJob);
                    var lr = new NativeArray<int>(lk.RowOf.ToArray(), Allocator.TempJob);
                    var lh = new NativeArray<float4>(lk.Holes.Count > 0 ? lk.Holes.ToArray() : new float4[1], Allocator.TempJob);
                    var ls = new NativeArray<float>(lk.HoleScale.Count > 0 ? lk.HoleScale.ToArray() : new[] { 1f }, Allocator.TempJob);
                    var lrh = new NativeArray<int2>(lk.RowHoles.ToArray(), Allocator.TempJob);
                    var lrr = new NativeArray<float>(lk.RowReach.ToArray(), Allocator.TempJob);
                    try { st = ClothCoverage.CoveredLook(mv, mi, sv, si, la, lr, lh, ls, lrh, lrr, ClothPart.CoverReach, lookOnly, covered, reveal); LookCoverages++; }
                    finally { la.Dispose(); lr.Dispose(); lh.Dispose(); ls.Dispose(); lrh.Dispose(); lrr.Dispose(); }
                }
                row.Vertices = st.Vertices;
                row.Revealed = st.Revealed;
                if (lookOnly) LookRevealed += st.Revealed;
                if (!device) { row.State = lookOnly ? ClothMaskSet.Game : "unavailable"; return null; }
                row.State = lookOnly ? ClothMaskSet.Game : ClothMaskSet.Coverage;
                Texture game = null;
                foreach (var m in mats)
                {
                    if (!m || !m.HasProperty(prop)) continue;
                    game = gameT.TryGetValue((m, prop), out var g) ? g : m.GetTexture(prop);
                    if (IsOwn(game)) game = null;
                    break;
                }
                if (!game) { row.State = ClothMaskSet.Game; return null; }
                var pixels = Read(game);
                if (pixels == null) { row.State = ClothMaskSet.Game; return null; }
                int w = game.width, h = game.height;
                var uv = new List<Vector2>();
                mesh.GetUVs(0, uv);
                if (uv.Count != nv) { row.State = ClothMaskSet.Game; return null; }
                var nuv = new NativeArray<float2>(nv, Allocator.TempJob);
                var revealed = new NativeArray<byte>(w * h, Allocator.TempJob);
                try
                {
                    for (int i = 0; i < nv; i++) nuv[i] = uv[i];
                    var rs = ClothCoverage.Raster(nuv, mi, reveal, w, h, ClothCoverage.DefaultGrow, revealed, default);
                    row.Texels = rs.Revealed;
                    var outp = new byte[pixels.Length];
                    Array.Copy(pixels, outp, pixels.Length);
                    for (int i = 0; i < w * h; i++)
                    {
                        if (revealed[i] == 0) continue;
                        outp[4 * i] = 255;
                        if (!lowerRule) outp[4 * i + 1] = 255;
                    }
                    bool mips = game.mipmapCount > 1;
                    var tex = new Texture2D(w, h, TextureFormat.RGBA32, mips, true) { name = "cloth.coverage " + game.name, wrapModeU = game.wrapModeU, wrapModeV = game.wrapModeV, filterMode = game.filterMode, anisoLevel = game.anisoLevel, hideFlags = HideFlags.DontSave };
                    tex.SetPixelData(outp, 0);
                    tex.Apply(mips, false);
                    OwnedTextures++;
                    return tex;
                }
                finally { nuv.Dispose(); revealed.Dispose(); }
            }
            finally { mv.Dispose(); mi.Dispose(); sv.Dispose(); si.Dispose(); covered.Dispose(); reveal.Dispose(); }
        }

        /// <summary>The game's mask texture as RGBA8 bytes (drawn into an 8-bit linear target, read back once per texture object).</summary>
        byte[] Read(Texture t)
        {
            if (readback.TryGetValue(t, out var b)) return b;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            RenderTexture tmp = null;
            try
            {
                var fmt = GraphicsFormat.R8G8B8A8_UNorm;
                tmp = RenderTexture.GetTemporary(new RenderTextureDescriptor(t.width, t.height, fmt, GraphicsFormat.None) { msaaSamples = 1 });
                Graphics.Blit(t, tmp);
                var rq = AsyncGPUReadback.Request(tmp, 0, fmt);
                rq.WaitForCompletion();
                if (rq.hasError) return null;
                b = rq.GetData<byte>().ToArray();
            }
            catch (Exception e)
            {
                Debug.LogWarning("cloth: a mask texture could not be read back: " + e.Message);
                return null;
            }
            finally { if (tmp) RenderTexture.ReleaseTemporary(tmp); }
            if (ReadbackMs == 0) ReadbackMs = sw.Elapsed.TotalMilliseconds;
            readback[t] = b;
            return b;
        }

        /// <summary>
        /// The source garment's triangles as drawn now (world): every cloth instance of the part's drape skinned now (its kept triangles), and its other
        /// drawn renderers skinned now. <paramref name="draped"/>: the part has a cloth instance with a drape.
        /// </summary>
        (List<Vector3> positions, List<int> indices) SourceTriangles(int kind, out bool draped, LookInputs look = null, bool all = false)
        {
            draped = false;
            var pos = new List<Vector3>();
            var idx = new List<int>();
            var r = c.R;
            string part = ClothPartKeys.Canonical("clothes:" + kind);
            var own = new HashSet<SkinnedMeshRenderer>();
            foreach (var i in c.Instances)
            {
                if (!ClothPartKeys.Same(i.Key.Part, part) || i.Sim == null) continue;
                own.Add(i.Smr);
                if (i.Sleeping) continue;
                if (i.HasDrape) draped = true;
                int np = i.Sim.Graph.ParticleCount;
                var x = new NativeArray<float3>(np, Allocator.TempJob);
                try
                {
                    i.WorldNow(x);
                    var rp = i.Sim.Graph.RenderToParticle;
                    int b = pos.Count;
                    for (int v = 0; v < rp.Length; v++) pos.Add(x[rp[v]]);
                    look?.Add(c.Look?.RowOf(i.Key), rp.Length);
                    var si = i.SourceIndices;
                    var rem = i.Removed;
                    for (int t = 0; t < si.Length / 3; t++)
                    {
                        if (rem != null && t < rem.Length && rem[t]) continue;
                        idx.Add(b + si[3 * t]); idx.Add(b + si[3 * t + 1]); idx.Add(b + si[3 * t + 2]);
                    }
                }
                finally { x.Dispose(); }
            }
            if ((!draped && !all) || r == null) return (pos, idx);
            foreach (var p in c.Part.WornOf(r))
            {
                if (!ClothPartKeys.Same(p.Part, part)) continue;
                foreach (var w in p.Renderers)
                {
                    var smr = c.Part.RendererOf(w);
                    if (!smr || own.Contains(smr) || !smr.gameObject.activeInHierarchy) continue;
                    var m = smr.sharedMesh;
                    if (!m || !m.isReadable) continue;
                    var sk = ClothReference.Skinned(smr, m);
                    int b = pos.Count;
                    pos.AddRange(sk.Positions);
                    foreach (var k in sk.Indices) idx.Add(b + k);
                    look?.Add(c.Look?.RowOf(smr), sk.Positions.Length);
                }
            }
            return (pos, idx);
        }

        /// <summary>(7.3a) The game column of a switch (11.2): with a source garment that draws the look, a revealed copy of the game's texture by the look's
        /// clause alone; otherwise none (the game's texture stands, 7.2).</summary>
        Texture2D LookColumn(string state, DrapeCoverageRow row, SkinnedMeshRenderer masked, int sourceKind, string prop, Material[] mats, bool lowerRule, bool device, Texture2D old)
        {
            if (state == ClothMaskSet.Game && lookOn && sourceKind >= 0 && c.Look != null && c.Look.CutsKind(sourceKind))
                return Compute(row, masked, sourceKind, prop, mats, lowerRule, device, old, true);
            if (old) { Object.DestroyImmediate(old); OwnedTextures--; }
            return null;
        }

        /// <summary>(7.3a) Masked vertices the game columns revealed in the last refresh, summed over the switches (0 when none ran; tests and the player probe; the
        /// body's own count is <c>Coverage.Upper.Revealed</c>).</summary>
        public int LookRevealed { get; private set; }

        /// <summary>(7.3a) The look of the source vertices in SourceTriangles' order: per vertex its row's stream (rest xyz, edge distance) or none (-1), per row
        /// its small holes and reach R.</summary>
        sealed class LookInputs
        {
            public readonly List<float4> Look = new List<float4>();
            public readonly List<int> RowOf = new List<int>();
            public readonly List<float4> Holes = new List<float4>();
            /// <summary>Each hole's scale sigma (the lead's 19:53 ruling "small holes stay small": S's hole scale of the row's look values).</summary>
            public readonly List<float> HoleScale = new List<float>();
            public readonly List<int2> RowHoles = new List<int2>();
            public readonly List<float> RowReach = new List<float>();
            public int Rows => RowReach.Count;

            public void Add(ClothLook.Row row, int vertices)
            {
                bool cuts = ClothLook.Cuts(row) && row.Stream.Length >= 4 * vertices;
                int k = -1;
                if (cuts)
                {
                    k = RowReach.Count;
                    RowHoles.Add(new int2(Holes.Count, row.Holes.Count));
                    foreach (var h in row.Holes) { Holes.Add(new float4(h.At.X, h.At.Y, h.At.Z, h.R)); HoleScale.Add(ClothLook.HoleScaleOf(row.Values, h.R)); }
                    RowReach.Add(row.Values.Reach);
                }
                for (int v = 0; v < vertices; v++)
                {
                    if (k < 0) { Look.Add(default); RowOf.Add(-1); continue; }
                    int o = 4 * v;
                    Look.Add(new float4(row.Stream[o], row.Stream[o + 1], row.Stream[o + 2], row.Stream[o + 3]));
                    RowOf.Add(k);
                }
            }
        }
    }

    public sealed partial class ClothChara
    {
        /// <summary>The masks of the block (null when every switch acts as game).</summary>
        public ClothMasks Masks { get; private set; }

        /// <summary>(7.3a) The look made rows narrowly (ClothLook.FollowHoles) since the masks last followed it: they follow at the next coverage refresh.</summary>
        internal bool MasksStale;

        void SyncMasks(CharaCloth block)
        {
            SyncLook(block);   // 7.3a: the tear look first (ClothLook.cs); its rows decide the masks' game column
            MasksStale = false;
            Masks = ClothMasks.Sync(this, Masks, block);
            if (Masks != null && CoverageDirty) RefreshCoverage();
        }

        /// <summary>(7.3a) The look and the masks again after an instance's copy changed outside Sync (a session's operation, a rebuild in place).</summary>
        internal void RefreshLook() => SyncMasks((R?.Node?.State as CharaNodeState)?.Cloth);

        void DropMasks()
        {
            DropLook();
            Masks?.Dispose();
            Masks = null;
            MasksStale = false;
        }

        /// <summary>The coverage computed again (a drape, a mask switch, a clothes state, the body or the build changed). (7.3a) A look followed narrowly
        /// brings its masks object along first.</summary>
        public void RefreshCoverage()
        {
            CoverageDirty = false;
            if (MasksStale)
            {
                MasksStale = false;
                Masks = ClothMasks.Sync(this, Masks, (R?.Node?.State as CharaNodeState)?.Cloth);
                CoverageDirty = false;
            }
            Masks?.Refresh();
        }
    }

    public sealed partial class ClothPart
    {
        /// <summary>The coverage of the character's switches as it stands after the last ApplyNow; null for a character that is not built.</summary>
        public DrapeCoverage Coverage(string nodeId)
        {
            var r = rt?.FindChara(nodeId);
            if (r == null || r.State != RealizationState.Built) return null;
            var c = CharaOf(nodeId);
            var m = c?.Masks;
            if (m == null)
            {
                // every switch acts as game
                var set = (r.Node?.State as CharaNodeState)?.Cloth?.Masks;
                var d = new DrapeCoverage();
                if (set != null) { d.Upper.State = Applied(set.AppliedUpper); d.Lower.State = Applied(set.AppliedLower); d.Bra.State = Applied(set.AppliedBra); }
                return d;
            }
            return new DrapeCoverage
            {
                Upper = Copy(m.Coverage.Upper), Lower = Copy(m.Coverage.Lower), Bra = Copy(m.Coverage.Bra),
            };
        }

        static string Applied(string s) => s == ClothMaskSet.Coverage ? ClothMaskSet.Game : s;
        static DrapeCoverageRow Copy(DrapeCoverageRow r) => new DrapeCoverageRow { State = r.State, Vertices = r.Vertices, Revealed = r.Revealed, Texels = r.Texels };
    }
}
