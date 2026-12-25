// One cloth instance: one worn garment renderer under the foundation. It follows its block entry (built, rebuilt or kept; values, definition, drape,
// grabs, broken seams and mode as the entry says), owns its kernel objects (graph, state, seams, grabs) and its renderer's mesh copy, and writes the
// vertex port: bind-space positions (each world position inverted by the vertex's blended skin matrix, so skinning carries the drape between solves)
// with normals and tangents turned by the particle's rotation.
//   still   no solve between settles: the drape is written once into the copy, in bind space (positions = the source's + the drape's offsets,
//           normals and tangents turned in bind space), so a load, an undo or a redo gives the same mesh bit for bit; a settle writes its frames
//           with the skin matrices of its start, and its end becomes the drape
//   live    solved at stage 810 in substeps of the scene clock; anchors re-skinned every frame; the port writes every frame with a substep
// A mesh another writer put on the renderer is adopted when its vertex count matches (the drape kept by vertex index), else the instance goes with
// cloth.meshChanged. Off: the source mesh back on the renderer, its bounds back, the copy destroyed (a suspend keeps the copy for the resume).
// 7.3, a torn garment: the drape's tear log replayed on the source's arrays (S's ClothTornMesh) gives the torn arrays
// (n + added vertices), the definition's removed triangles applied by source parent, then the double-sided duplication; the per-vertex arrays, the copy and the
// graph are the torn ones (the graph's weld and attachments given, the lead's ruling 04:51), the drape's offsets the decoded ones (ClothTearLog.TornOffsets),
// the pieces detached. Without a tear none of it runs: every path is 7.2's.
using System;
using System.Collections.Generic;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    public sealed class ClothInstance : IDisposable
    {
        public readonly ClothChara Owner;
        public ClothGarmentKey Key;
        public readonly SkinnedMeshRenderer Smr;
        public Mesh Source { get; private set; }
        public Mesh Copy { get; private set; }
        /// <summary>(7.3a) Bumped whenever the copy is replaced or its triangles change: the tear look derives channel 6 again (ClothLook).</summary>
        public int CopyVersion { get; private set; }
        Bounds sourceBounds;
        // the renderer's bounds when the copy was suspended, put back at the resume
        Bounds resumeBounds;
        bool suspended;
        // the source has normals / tangents (absent ones are never written); the copy differs from the source (a drape or a solve was written)
        bool hasNormals, hasTangents, written;

        // the source mesh, per render vertex (the weights and bones as they act: the drape's re-painted ones (7.2) when it has them, else the source's)
        NativeArray<float3> srcPos, srcNormal;
        NativeArray<float4> srcTangent;
        NativeArray<int4> boneIndex;
        NativeArray<float4> boneWeight;
        NativeArray<int> indices;
        Matrix4x4[] bindposes;
        Transform[] bones;
        /// <summary>Per bone, now: bones[k].localToWorldMatrix x bindposes[k] (zero for a missing bone).</summary>
        public NativeArray<float4x4> Skin;
        /// <summary>Per bone, identity: the bind-space write of a still drape.</summary>
        NativeArray<float4x4> identity;

        public ClothSim Sim { get; private set; }
        /// <summary>Per particle: the bind position the anchors skin (the drape's, else the source's).</summary>
        NativeArray<float3> bindPP;
        float[] drapeOffsets;
        public bool HasDrape => drapeOffsets != null;

        // 7.2: the drape as read (frozen vertices, re-painted weights, added bones), the renderer's own bones and the source's bind poses (the weights
        // re-painted replace the copy's bone weights and bind poses and the renderer's bones while the instance holds its copy), the copy's shape
        // (removed triangles of the definition's section 5, double-sided)
        ClothDrape drape;
        Transform[] sourceBones;
        Matrix4x4[] sourceBindposes;
        bool weightsActing, bonesReplaced, copyDoubled;
        const string SourceShape = "1|-";
        string topologySig = SourceShape;
        bool[] removed;
        /// <summary>The drape as read from the entry (null when undraped).</summary>
        public ClothDrape Drape => drape;
        /// <summary>The copy holds a back face for every kept triangle (double-sided): 2n vertices.</summary>
        public bool Doubled => copyDoubled;
        /// <summary>The triangles of the definition's section 5 that act (null: every face kept).</summary>
        public bool[] Removed => removed;
        /// <summary>Re-painted weights act (the drape's sections 3 and 4).</summary>
        public bool WeightsActing => weightsActing;
        /// <summary>The source mesh's positions, normals, triangles (every submesh in submesh order), the acting bone weights; read-only views for the runtime.</summary>
        public NativeArray<float3> SourcePositions => srcPos;
        public NativeArray<float3> SourceNormals => srcNormal;
        public NativeArray<int> SourceIndices => indices;
        public NativeArray<int4> BoneIndex => boneIndex;
        public NativeArray<float4> BoneWeight => boneWeight;
        public NativeArray<float3> BindPositions => bindPP;
        public Transform[] Bones => bones;
        public Matrix4x4[] Bindposes => bindposes;
        public int RenderVertexCount => srcPos.IsCreated ? srcPos.Length : 0;

        public string Mode = ClothPartEntry.ModeStill;
        public bool IsLive => Mode == ClothPartEntry.ModeLive;
        public ClothPartValues Values = new ClothPartValues();
        public ClothDefinition Definition;
        public readonly List<string> Findings = new List<string>();
        // the findings by origin (Findings is composed from them): the entry's definition and values, the drape's read, the build's, the grabs'
        readonly List<string> entryFindings = new List<string>(), drapeFindings = new List<string>(), buildFindings = new List<string>(), grabFindings = new List<string>();
        readonly List<(string id, int kid, ClothPoint to, float radius, float compliance, int vertex)> grabs = new List<(string, int, ClothPoint, float, float, int)>();
        string sigBuild, sigDrape, sigGrabs, sigBroken;
        /// <summary>Seams broken now (kernel flags), in the definition's order of the applied seams.</summary>
        public int BrokenCount => Sim?.Seams?.BrokenCount ?? 0;
        public int GrabCount => grabs.Count;
        /// <summary>(7.3) The grabs as the instance holds them, in the entry's order: id, the solver's id, the target, radius, compliance, centre vertex (no copy).</summary>
        internal IReadOnlyList<(string id, int kid, ClothPoint to, float radius, float compliance, int vertex)> GrabRows => grabs;
        /// <summary>(7.3) The signature of the grabs applied last (the follow's watch re-bases its points when it changes).</summary>
        internal string GrabSig => sigGrabs;
        public int Layer => Values.Layer;
        /// <summary>The live clock's accumulator (seconds).</summary>
        public float Accum;
        /// <summary>Substeps dropped in running frames over the cap (live).</summary>
        public long Dropped;
        /// <summary>Port writes (frames written) and vertices kept at their source by a singular skin matrix.</summary>
        public long PortWrites;
        public int SingularLast;
        /// <summary>True while a settle of the owner runs this instance or waits to.</summary>
        public bool Settling;
        /// <summary>A settle or a session ended on this instance and its kept drape is not applied yet (the entry's change reaches it at the
        /// part's next apply, which rebuilds it): the reads give the solved positions until then, as 7.1's did.</summary>
        public bool KeptAhead;
        /// <summary>The hidden renderer (a clothes state) or a node in the graveyard: no solve, no write, the drape kept.</summary>
        public bool Sleeping => !Smr || !Smr.gameObject.activeInHierarchy || Owner.Buried;

        readonly List<Vector3> posList = new List<Vector3>();
        readonly List<Vector3> nrmList = new List<Vector3>();
        readonly List<Vector4> tanList = new List<Vector4>();

        // 7.3: the tear (spec 8.11): the source as arrays, the untorn graph's particles and attachments, the torn mesh and its log (the drape's, or a session's
        // working ones), the definition's removed triangles over the source's, the copy's triangles per submesh, the pieces (particle sets)
        ClothMeshArrays sourceArrays;
        ClothSourceGraph sourceGraph;
        ClothTornMesh torn;
        ClothTearLog tornLog;
        bool[] removedSource;
        int[] tornSubCounts;
        int sourceN, sourceT;
        readonly List<int[]> pieces = new List<int[]>();
        /// <summary>(7.3) The working torn mesh (null: untorn) and its log.</summary>
        public ClothTornMesh Torn => torn;
        public ClothTearLog TornLog => tornLog;
        public bool IsTorn => torn != null;
        /// <summary>(7.3) The source mesh's render vertices (the drape's n) and triangles.</summary>
        public int SourceVertexCount => sourceN;
        public int SourceTriangleCount => sourceT;
        /// <summary>(7.3) Render vertices the tears added; the tear log's operations; the pieces' particle sets (spec 8.6).</summary>
        public int AddedVertices => torn?.AddedVertices ?? 0;
        public int TearOperations => tornLog?.Operations.Count ?? 0;
        public IReadOnlyList<int[]> PieceSets => pieces;
        /// <summary>(7.3) The definition's removed triangles over the source's while torn (spec 8.11 step 3).</summary>
        public bool[] RemovedSource => removedSource;
        /// <summary>(7.3) The source mesh as S's arrays (spec 8.11 step 1).</summary>
        public ClothMeshArrays SourceArrays => sourceArrays ??= ClothTopology.ArraysOf(Source);
        public ClothSourceGraph SourceGraph => sourceGraph;
        /// <summary>(7.3, tests) The last tear operation's counts (a cut's edge vertices, copies and the ones left whole).</summary>
        public string LastTearStats;
        /// <summary>(7.3, tests) The drape's offsets per render vertex as the instance holds them (n, or n + added when torn); null when undraped.</summary>
        public float[] InstanceOffsets => drapeOffsets;

        ClothInstance(ClothChara owner, SkinnedMeshRenderer smr, ClothGarmentKey key)
        {
            Owner = owner;
            Smr = smr;
            Key = key;
        }

        /// <summary>
        /// The refusal of a worn renderer whose mesh the build cannot read (no CPU copy): "cloth.meshUnreadable: &lt;renderer&gt; of &lt;part&gt; (&lt;item ref&gt;)
        /// cannot be read by this build (its bundle ships the mesh without CPU access), so it stays as it is". cloth.use's refusal and warning and an
        /// entry's refusal at the build use it.
        /// </summary>
        public static string UnreadableText(string renderer, string part, string itemRef) =>
            ClothFindings.MeshUnreadable + ": " + renderer + " of " + part + " (" + itemRef + ") cannot be read by this build (its bundle ships the mesh without CPU access), so it stays as it is";

        /// <summary>The instance of one entry on its renderer, or null with the reason in <paramref name="why"/> (cloth.meshUnreadable, ...).</summary>
        public static ClothInstance Make(ClothChara owner, SkinnedMeshRenderer smr, ClothPartEntry e, out string why)
        {
            why = null;
            var src = smr ? smr.sharedMesh : null;
            if (ClothMeshes.IsOwned(src)) src = owner.Part.SourceOf(smr) ?? src;
            if (!src) { why = ClothFindings.MeshChanged + ": " + e.Renderer + " has no mesh"; return null; }
            if (!src.isReadable) { why = UnreadableText(e.Renderer, e.Part, e.Key.Ref); return null; }
            if (src.vertexCount != e.Vertices) { why = ClothFindings.MeshChanged + ": " + e.Renderer + " has " + src.vertexCount + " vertices, the entry " + e.Vertices; return null; }
            var inst = new ClothInstance(owner, smr, e.Key);
            try
            {
                inst.ReadSource(src);
                inst.Copy = ClothMeshes.Copy(src, e.IsLive);
                inst.CopyChanged();
                inst.sourceBounds = smr.localBounds;
                inst.Source = src;
                smr.sharedMesh = inst.Copy;
                owner.Part.NoteSource(smr, src);
                inst.Apply(e, true);
                return inst;
            }
            catch (Exception ex)
            {
                inst.Dispose();
                why = "cloth.buildFailed: " + ex.GetType().Name + ": " + ex.Message;
                return null;
            }
        }

        void ReadSource(Mesh m)
        {
            DisposeSource();
            torn = null;
            tornLog = null;
            removedSource = null;
            tornSubCounts = null;
            sourceArrays = null;
            sourceGraph = null;
            pieces.Clear();
            ReadVertexArrays(m);
            bindposes = m.bindposes;
            // the renderer's own bones (while re-painted weights act, the renderer holds them followed by the added bones)
            if (!bonesReplaced || sourceBones == null) sourceBones = Smr.bones;
            bones = sourceBones;
            sourceBindposes = bindposes;
            weightsActing = false;
            copyDoubled = false;
            topologySig = SourceShape;   // the copy is the source's shape until a definition removes faces or makes it double-sided
            Skin = new NativeArray<float4x4>(bindposes.Length, Allocator.Persistent);
            identity = new NativeArray<float4x4>(bindposes.Length, Allocator.Persistent);
            for (int k = 0; k < identity.Length; k++) identity[k] = float4x4.identity;
            ReadSkin();
        }

        /// <summary>The source mesh's per-vertex arrays (positions, normals, tangents, the four weights) and its triangles.</summary>
        void ReadVertexArrays(Mesh m)
        {
            int n = m.vertexCount;
            var v = m.vertices;
            var nr = m.normals;
            var tg = m.tangents;
            var bw = m.boneWeights;
            hasNormals = nr.Length == n;
            hasTangents = tg.Length == n;
            srcPos = new NativeArray<float3>(n, Allocator.Persistent);
            srcNormal = new NativeArray<float3>(n, Allocator.Persistent);
            srcTangent = new NativeArray<float4>(n, Allocator.Persistent);
            boneIndex = new NativeArray<int4>(n, Allocator.Persistent);
            boneWeight = new NativeArray<float4>(n, Allocator.Persistent);
            for (int i = 0; i < n; i++)
            {
                srcPos[i] = v[i];
                srcNormal[i] = nr.Length == n ? (float3)nr[i] : float3.zero;
                srcTangent[i] = tg.Length == n ? (float4)tg[i] : float4.zero;
                if (bw.Length == n)
                {
                    var w = bw[i];
                    boneIndex[i] = new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3);
                    boneWeight[i] = new float4(w.weight0, w.weight1, w.weight2, w.weight3);
                }
            }
            indices = new NativeArray<int>(m.triangles, Allocator.Persistent);
            sourceN = n;
            sourceT = indices.Length / 3;
        }

        /// <summary>The skin matrices now (bones[k].localToWorldMatrix x bindposes[k]).</summary>
        public void ReadSkin()
        {
            for (int k = 0; k < Skin.Length; k++)
                Skin[k] = k < bones.Length && bones[k] ? (float4x4)(bones[k].localToWorldMatrix * bindposes[k]) : float4x4.zero;
        }

        public void ReadSkin(NativeArray<float4x4> into)
        {
            for (int k = 0; k < into.Length; k++)
                into[k] = k < bones.Length && bones[k] ? (float4x4)(bones[k].localToWorldMatrix * bindposes[k]) : float4x4.zero;
        }

        // ------------------------------------------------------------ the entry

        static string Sig(ClothValueSet v) => v == null || v.IsEmpty ? "" : v.ToJObject().ToString(Newtonsoft.Json.Formatting.None);

        /// <summary>
        /// Takes the entry: a changed definition, values or drape rebuild the kernel objects from the pose now; changed grabs or broken seams are set on
        /// what is there; the mode switches still and live (to still: the stored drape written again, the last live frame dropped). A first call builds.
        /// </summary>
        public void Apply(ClothPartEntry e, bool first = false)
        {
            var res = Owner.Part.Res;
            entryFindings.Clear();
            Key = e.Key;
            bool wasLive = IsLive;
            Mode = e.AppliedMode;
            var def = ClothEdits.DefinitionOf(e, res, out string why);
            if (def == null)
            {
                entryFindings.Add(why);
                def = new ClothDefinition(e.Key);
            }
            else if (e.Def != null && !def.KeyMatches(e.Key))
            {
                entryFindings.Add(ClothFindings.DefMismatch + ": the definition " + e.Def + " is of " + def.Key + ", not of this garment; the defaults act");
                def = new ClothDefinition(e.Key);
            }
            var fl = new FindingList();
            var values = ClothValues.Part(e.Values, def.Values, def.Layer, e.Part, fl, e.Part + " " + e.Renderer);
            foreach (var f in fl) entryFindings.Add(f.Code + ": " + f.Message);
            string build = (e.Def ?? "-") + "|" + Sig(e.Values);
            string drape = e.Drape ?? "-";
            bool rebuild = first || Sim == null || build != sigBuild || drape != sigDrape;
            Definition = def;
            Values = values;
            if (rebuild)
            {
                sigBuild = build;
                sigDrape = drape;
                sigGrabs = sigBroken = null;
                ReadDrape(e, res);
                Build();
            }
            else if (wasLive && !IsLive && Sim != null && !suspended)
            {
                // live to still: the stored drape (or the undraped source) written again in bind space, as a load writes it; the last live frame goes
                PoseNow();
                Sim.State.ResetToAnchors();
                FreezeFromDrape();
                WriteRest();
            }
            string grabSig = string.Join(";", e.AppliedGrabs().ConvertAllToStrings());
            if (grabSig != sigGrabs)
            {
                sigGrabs = grabSig;
                SetGrabs(e);
            }
            string broken = string.Join(",", e.Broken);
            if (broken != sigBroken)
            {
                sigBroken = broken;
                SetBroken(e.Broken);
            }
            ComposeFindings();
            if (Copy && IsLive) Copy.MarkDynamic();
        }

        /// <summary>The instance's findings by origin, composed in this order: the entry's (definition, values), the drape's, the build's, the grabs'.</summary>
        void ComposeFindings()
        {
            Findings.Clear();
            Findings.AddRange(entryFindings);
            Findings.AddRange(drapeFindings);
            Findings.AddRange(buildFindings);
            Findings.AddRange(grabFindings);
        }

        void ReadDrape(ClothPartEntry e, ResStore res)
        {
            drapeFindings.Clear();
            drapeOffsets = null;
            drape = null;
            if (e.Drape == null) return;
            var b = res?.Get(e.Drape);
            if (b == null) { drapeFindings.Add(ClothFindings.BlobMissing + ": " + e.Drape + " is not in the scene; the garment is undraped"); return; }
            if (!ClothBlobs.TryReadDrape(b, out var d, out string err)) { drapeFindings.Add(ClothFindings.BlobCorrupt + ": " + err); return; }
            if (!d.Matches(sourceN)) { drapeFindings.Add(ClothFindings.DrapeMismatch + ": the drape has " + d.Vertices + " vertices, the mesh " + sourceN + "; it is dropped"); return; }
            drapeOffsets = d.Offsets;
            drape = d;
        }

        /// <summary>The kernel objects from the source mesh, the pose now, the definition, the values and the drape; the drape written into the copy.</summary>
        void Build()
        {
            buildFindings.Clear();
            KeptAhead = false;
            Sim?.Dispose();
            Sim = null;
            if (bindPP.IsCreated) bindPP.Dispose();
            SetTear();
            ApplyShape();
            ReadSkin();
            var opt = GraphOptions();
            NativeArray<int> kept = default, weld = default;
            NativeArray<int2> attachPairs = default;
            ClothGraph g;
            try
            {
                kept = KeptIndices();
                var mesh = new ClothMeshData { Vertices = srcPos, Indices = kept.IsCreated ? kept : indices, BoneIndex = boneIndex, BoneWeight = boneWeight, SkinMatrices = Skin };
                if (torn != null)
                {
                    // 7.3: the untorn graph's particles and attachments at this pose, the torn graph's weld from them (the lead's ruling 04:51)
                    sourceGraph = null;
                    var sg = SourceGraphFor(opt);
                    weld = new NativeArray<int>(ClothTopology.WeldOf(sg, tornLog, torn), Allocator.TempJob);
                    attachPairs = new NativeArray<int2>(sg.Attach, Allocator.TempJob);
                    mesh.Weld = weld;
                    mesh.AttachPairs = attachPairs;
                }
                g = ClothGraph.Build(mesh, opt);
            }
            finally
            {
                if (kept.IsCreated) kept.Dispose();
                if (weld.IsCreated) weld.Dispose();
                if (attachPairs.IsCreated) attachPairs.Dispose();
            }
            int np = g.ParticleCount;
            bindPP = new NativeArray<float3>(np, Allocator.Persistent);
            for (int k = 0; k < np; k++)
            {
                int v = g.ParticleVertex[k];
                bindPP[k] = drapeOffsets != null ? srcPos[v] + new float3(drapeOffsets[3 * v], drapeOffsets[3 * v + 1], drapeOffsets[3 * v + 2]) : g.BindPosition[k];
            }
            if (drapeOffsets != null)
            {
                var world = new NativeArray<float3>(np, Allocator.TempJob);
                try
                {
                    ClothSolver.SkinAnchors(g, bindPP, Skin, world);
                    g.SetReference(world);
                }
                finally { world.Dispose(); }
            }
            Sim = new ClothSim(g);
            var mult = Definition.MultipliersOrDefault();
            if (torn != null) mult = TornMultipliers(mult);
            using (var m = new NativeArray<byte>(mult, Allocator.TempJob)) Sim.State.SetMaxDistance(g, Values.MaxDistance, m);
            DetachPieces();
            bool pins = false;
            for (int k = 0; k < np && !pins; k++) pins = (Sim.State.Flags[k] & ClothFlags.Pinned) != 0 && (Sim.State.Flags[k] & ClothFlags.Stray) == 0;
            if (pins) Sim.State.BuildLongRange(g);
            var seams = new List<ClothSeam>(Definition.AppliedSeams());
            if (seams.Count > 0)
            {
                var pairs = new int2[seams.Count];
                var brk = new float[seams.Count];
                var kind = new byte[seams.Count];
                for (int i = 0; i < seams.Count; i++)
                {
                    int a = Mathf.Clamp(seams[i].A, 0, srcPos.Length - 1), b = Mathf.Clamp(seams[i].B, 0, srcPos.Length - 1);
                    pairs[i] = new int2(a, b);
                    brk[i] = seams[i].Break;
                    kind[i] = seams[i].Kind;
                }
                Sim.SetSeams(ClothSeams.FromRenderPairs(g, pairs, brk, kind));
            }
            PoseNow();
            Sim.State.ResetToAnchors();
            FreezeFromDrape();
            WriteRest();
        }

        // ------------------------------------------------------------ 7.2: the drape's frozen vertices, re-painted weights, removed flaps, double-sided

        /// <summary>The drape's frozen render vertices frozen as particles where they are (the drape skinned now); nothing for a drape without them.</summary>
        void FreezeFromDrape()
        {
            if (drape?.Frozen == null || Sim == null) return;
            var rp = Sim.Graph.RenderToParticle;
            var frozen = torn != null ? ClothTearLog.TornFrozen(drape) : drape.Frozen;
            if (frozen == null) return;
            int n = Math.Min(frozen.Length, rp.Length);
            for (int v = 0; v < n; v++)
                if (frozen[v]) Sim.State.Freeze(rp[v]);
        }

        /// <summary>The frozen set of the particles now, per render vertex (null when none is frozen).</summary>
        public bool[] FrozenNow()
        {
            if (Sim == null || !Sim.State.Hold.IsCreated) return null;
            var rp = Sim.Graph.RenderToParticle;
            bool[] f = null;
            for (int v = 0; v < rp.Length; v++)
                if (Sim.State.IsFrozen(rp[v])) (f ??= new bool[rp.Length])[v] = true;
            return f;
        }

        /// <summary>The source's triangles without the removed ones (null array when none is removed).</summary>
        NativeArray<int> KeptIndices()
        {
            if (removed == null) return default;
            int t = indices.Length / 3, keep = 0;
            for (int i = 0; i < t; i++) if (!removed[i]) keep++;
            var a = new NativeArray<int>(keep * 3, Allocator.TempJob);
            int o = 0;
            for (int i = 0; i < t; i++)
            {
                if (removed[i]) continue;
                a[o++] = indices[3 * i]; a[o++] = indices[3 * i + 1]; a[o++] = indices[3 * i + 2];
            }
            return a;
        }

        /// <summary>
        /// The copy's shape and skin data as the definition and the drape say (7.2): the removed triangles (section 5) out of the copy's index
        /// buffer and of the graph, the back faces of a double-sided copy, the drape's re-painted weights and added bones on the copy and the renderer.
        /// An instance without them keeps 7.1's copy untouched.
        /// </summary>
        void ApplyShape()
        {
            if (torn != null) { ApplyTornShape(); return; }
            int t = indices.Length / 3;
            var fl = new FindingList();
            removed = Definition?.RemovedFor(t, fl, Key.Part + " " + Key.Renderer);
            foreach (var f in fl) buildFindings.Add(f.Code + ": " + f.Message);
            ApplyWeights();
            bool doubled = Values.DoubleSided;
            string sig = (doubled ? "2|" : "1|") + RemovedSig(removed);
            if (sig == topologySig || !Copy || Source == null) return;
            if (doubled && Source.blendShapeCount > 0)
            {
                buildFindings.Add(ClothFindings.Range + ": " + Key.Renderer + " has blend shapes, so it is not made double-sided");
                doubled = false;
                sig = "1|" + RemovedSig(removed);
                if (sig == topologySig) return;
            }
            if (doubled != copyDoubled)
            {
                // a copy of the other vertex count: a new one (the renderer draws it from now on)
                var old = Copy;
                Copy = doubled ? ClothMeshes.CopyDoubleSided(Source, IsLive) : ClothMeshes.Copy(Source, IsLive);
                if (weightsActing) PutWeights(Copy);
                if (Smr.sharedMesh == old) Smr.sharedMesh = Copy;
                ClothMeshes.Destroy(old);
                copyDoubled = doubled;
                written = doubled;
            }
            ClothMeshes.SetTopology(Copy, Source, removed, copyDoubled);
            topologySig = sig;
            CopyChanged();
        }

        static string RemovedSig(bool[] r)
        {
            if (r == null) return "-";
            var sb = new System.Text.StringBuilder(r.Length / 4 + 8);
            int run = 0;
            bool cur = false;
            foreach (var b in r)
            {
                if (b == cur) { run++; continue; }
                sb.Append(run).Append(',');
                cur = b;
                run = 1;
            }
            sb.Append(run);
            return sb.ToString();
        }

        /// <summary>The drape's re-painted weights and added bones act (or the source's come back): the arrays the graph and the port read, the copy, the renderer's bones.</summary>
        void ApplyWeights()
        {
            string problem = drape != null && drape.HasWeights ? drape.WeightsProblem(sourceBones?.Length ?? 0) : null;
            if (problem != null) buildFindings.Add(ClothFindings.Range + ": the drape's weights name a bone it lacks (" + problem + "); the garment's own weights act");
            bool want = drape != null && drape.HasWeights && problem == null;
            if (want)
            {
                int n = srcPos.Length;
                var dbi = drape.BoneIndices;
                var dbw = drape.BoneWeights;
                // 7.3: a torn garment's added vertices take their parents' re-painted weights merged (spec 8.11)
                if (torn != null && drape.Tear != null && ClothTearLog.TornWeights(drape, out var tbi, out var tbw)) { dbi = tbi; dbw = tbw; }
                n = Math.Min(n, dbi.Length / 4);
                for (int v = 0; v < n; v++)
                {
                    int o = 4 * v;
                    boneIndex[v] = new int4(dbi[o], dbi[o + 1], dbi[o + 2], dbi[o + 3]);
                    boneWeight[v] = new float4(dbw[o], dbw[o + 1], dbw[o + 2], dbw[o + 3]);
                }
                var added = drape.AddedBones ?? new List<ClothAddedBone>();
                var b = new Transform[sourceBones.Length + added.Count];
                var bp = new Matrix4x4[sourceBindposes.Length + added.Count];
                Array.Copy(sourceBones, b, sourceBones.Length);
                Array.Copy(sourceBindposes, bp, sourceBindposes.Length);
                for (int i = 0; i < added.Count; i++)
                {
                    b[sourceBones.Length + i] = ClothReference.BoneAt(Smr, added[i].Path);
                    bp[sourceBindposes.Length + i] = ClothReference.Matrix(added[i].BindPose);
                }
                SetBones(b, bp);
                weightsActing = true;
                // a torn garment's copy is replaced next by NewTornCopy, which writes the acting weights itself
                if (torn == null) PutWeights(Copy);
                if (Smr && !suspended) { Smr.bones = bones; bonesReplaced = true; }
                return;
            }
            if (!weightsActing && !bonesReplaced) return;
            var bw = Source ? Source.boneWeights : null;
            for (int v = 0; bw != null && v < bw.Length && v < boneIndex.Length; v++)
            {
                var w = bw[v];
                boneIndex[v] = new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3);
                boneWeight[v] = new float4(w.weight0, w.weight1, w.weight2, w.weight3);
            }
            SetBones(sourceBones, sourceBindposes);
            // an untorn copy gets the source's weights (both halves of a double-sided one); a torn copy is replaced next (NewTornCopy)
            if (torn == null && Copy && Source)
            {
                if (Copy.vertexCount == Source.vertexCount) { if (ClothMeshes.MayWrite(Copy)) { Copy.bindposes = sourceBindposes; Copy.boneWeights = Source.boneWeights; } }
                else PutWeights(Copy);
            }
            if (Smr && bonesReplaced) Smr.bones = sourceBones;
            bonesReplaced = false;
            weightsActing = false;
        }

        void SetBones(Transform[] b, Matrix4x4[] bp)
        {
            bones = b;
            bindposes = bp;
            if (Skin.IsCreated && Skin.Length == bp.Length) return;
            if (Skin.IsCreated) Skin.Dispose();
            if (identity.IsCreated) identity.Dispose();
            Skin = new NativeArray<float4x4>(bp.Length, Allocator.Persistent);
            identity = new NativeArray<float4x4>(bp.Length, Allocator.Persistent);
            for (int k = 0; k < identity.Length; k++) identity[k] = float4x4.identity;
        }

        /// <summary>The acting weights and bind poses into a copy (its back half too when doubled).</summary>
        void PutWeights(Mesh m)
        {
            if (!m || !ClothMeshes.MayWrite(m)) return;
            int n = srcPos.Length, total = m.vertexCount;
            var w = new BoneWeight[total];
            for (int i = 0; i < total; i++)
            {
                int v = i < n ? i : i - n;
                var bi = boneIndex[v];
                var bw = boneWeight[v];
                w[i] = new BoneWeight { boneIndex0 = bi.x, boneIndex1 = bi.y, boneIndex2 = bi.z, boneIndex3 = bi.w, weight0 = bw.x, weight1 = bw.y, weight2 = bw.z, weight3 = bw.w };
            }
            m.bindposes = bindposes;
            m.boneWeights = w;
        }

        /// <summary>
        /// EN11: the particles' world positions now into <paramref name="into"/> (particle count long): a still instance's drape skinned with the
        /// renderer's bone matrices as they stand at the call (no state changed: the same bones give the same bits); a live instance's, or one a
        /// settle or a session solves, as last solved; one whose settle or session ended, as solved, until its kept drape is applied.
        /// </summary>
        public void WorldNow(NativeArray<float3> into)
        {
            if (Sim == null) return;
            if (IsLive || Settling || KeptAhead || Owner.SessionSolves(this)) { NativeArray<float3>.Copy(Sim.State.X, into); return; }
            var sk = new NativeArray<float4x4>(Skin.Length, Allocator.TempJob);
            try
            {
                ReadSkin(sk);
                ClothSolver.SkinAnchors(Sim.Graph, bindPP, sk, into);
            }
            finally { sk.Dispose(); }
        }

        /// <summary>A still instance's drape skinned with <paramref name="skin"/> (a snapshot's matrices) into <paramref name="into"/>; no state changed.</summary>
        public void WorldAt(NativeArray<float4x4> skin, NativeArray<float3> into)
        {
            if (Sim == null) return;
            ClothSolver.SkinAnchors(Sim.Graph, bindPP, skin, into);
        }

        /// <summary>The source garment's particles skinned with <paramref name="skin"/> (the undeformed shape at a pose): restore's and shrink's source.</summary>
        public void SourceAt(NativeArray<float4x4> skin, NativeArray<float3> into)
        {
            if (Sim == null) return;
            ClothSolver.SkinAnchors(Sim.Graph, Sim.Graph.BindPosition, skin, into);
        }

        /// <summary>The renderer's own bones (without the drape's added bones).</summary>
        public Transform[] SourceBones => sourceBones;

        /// <summary>
        /// The source triangle (every submesh in submesh order) of a triangle of the copy as drawn: removed triangles are not in the copy, a double-sided
        /// copy's back triangle maps to its front. -1 when out of range.
        /// </summary>
        public int SourceTriangleOfCopy(int copyTriangle)
        {
            if (copyTriangle < 0 || !Source) return -1;
            if (torn != null)
            {
                // 7.3: a torn copy's triangles are the instance's index list (each submesh's drawn triangles, doubled per submesh when double-sided)
                if (!copyDoubled) return copyTriangle < indices.Length / 3 ? copyTriangle : -1;
                int c1 = 0, t1 = 0;
                for (int s = 0; tornSubCounts != null && s < tornSubCounts.Length; s++)
                {
                    int nt = tornSubCounts[s];
                    if (copyTriangle < c1 + 2 * nt) { int k = copyTriangle - c1; return t1 + (k >= nt ? k - nt : k); }
                    c1 += 2 * nt;
                    t1 += nt;
                }
                return -1;
            }
            if (removed == null && !copyDoubled) return copyTriangle < indices.Length / 3 ? copyTriangle : -1;
            int t0 = 0, c0 = 0;
            for (int s = 0; s < Source.subMeshCount; s++)
            {
                int nt = (int)(Source.GetSubMesh(s).indexCount / 3);
                int kept = 0;
                for (int t = t0; t < t0 + nt; t++) if (removed == null || t >= removed.Length || !removed[t]) kept++;
                int span = copyDoubled ? 2 * kept : kept;
                if (copyTriangle < c0 + span)
                {
                    int k = copyTriangle - c0;
                    if (k >= kept) k -= kept;
                    for (int t = t0; t < t0 + nt; t++)
                    {
                        if (removed != null && t < removed.Length && removed[t]) continue;
                        if (k-- == 0) return t;
                    }
                    return -1;
                }
                c0 += span;
                t0 += nt;
            }
            return -1;
        }

        /// <summary>The weight change a re-paint counts (the lead's counting rule for DO5): the vertex's set of bones with weight > 0 differs, or a
        /// bone's weight differs by more than 1e-4, so the transfer's float noise on unchanged weights is no change.</summary>
        static bool WeightsDiffer(int4 ia, float4 wa, int4 ib, float4 wb)
        {
            for (int s = 0; s < 4; s++)
            {
                if (wa[s] > 0f)
                {
                    float other = BoneSum(ia[s], ib, wb);
                    if (other <= 0f || math.abs(BoneSum(ia[s], ia, wa) - other) > 1e-4f) return true;
                }
                if (wb[s] > 0f && BoneSum(ib[s], ia, wa) <= 0f) return true;
            }
            return false;
        }

        static float BoneSum(int bone, int4 i, float4 w)
        {
            float t = 0f;
            for (int s = 0; s < 4; s++) if (i[s] == bone && w[s] > 0f) t += w[s];
            return t;
        }

        /// <summary>
        /// A re-paint from <paramref name="parts"/> (the source's meshes skinned now, with their bones): per particle the closest point's weights within the
        /// reach and the angle, the rest filled from the neighbours (the kernel's transfer); bones the garment lacks appended (bind pose of this frame); the
        /// bind positions recomputed with the new weights so the shape now is kept. The drape returned keeps the frozen set and unknown sections. No edit.
        /// </summary>
        internal DrapeWeights Repaint(List<ClothReference.Part> parts, string source, string reference, CharaRealization r)
        {
            var g = Sim.Graph;
            int np = g.ParticleCount, nv = srcPos.Length;
            var target = new List<Transform>(sourceBones);
            var index = new Dictionary<Transform, int>();
            for (int i = 0; i < sourceBones.Length; i++) if (sourceBones[i] && !index.ContainsKey(sourceBones[i])) index[sourceBones[i]] = i;
            var added = new List<Transform>();
            var addedPoses = new List<Matrix4x4>();
            var charaRoot = r?.Root ? r.Root.transform : null;
            int Map(Transform t)
            {
                if (!t) return -1;
                if (index.TryGetValue(t, out int k)) return k;
                if (!charaRoot || !t.IsChildOf(charaRoot)) return -1;
                int ni = target.Count;
                target.Add(t);
                index[t] = ni;
                added.Add(t);
                addedPoses.Add(t.worldToLocalMatrix * Smr.localToWorldMatrix);
                return ni;
            }
            int total = 0, tris = 0;
            foreach (var p in parts) { total += p.Positions.Length; tris += p.Indices.Length; }
            var sp = new NativeArray<float3>(total, Allocator.TempJob);
            var si = new NativeArray<int>(tris, Allocator.TempJob);
            var sbi = new NativeArray<int4>(total, Allocator.TempJob);
            var sbw = new NativeArray<float4>(total, Allocator.TempJob);
            var pos = new NativeArray<float3>(np, Allocator.TempJob);
            var own = new NativeArray<int>(nv, Allocator.TempJob);
            var oi = new NativeArray<int4>(nv, Allocator.TempJob);
            var ow = new NativeArray<float4>(nv, Allocator.TempJob);
            var status = new NativeArray<byte>(nv, Allocator.TempJob);
            try
            {
                int vo = 0, io = 0;
                foreach (var p in parts)
                {
                    var map = new int[p.Bones?.Length ?? 0];
                    for (int k = 0; k < map.Length; k++) map[k] = Map(p.Bones[k]);
                    int M(int b) => b >= 0 && b < map.Length ? map[b] : -1;
                    for (int v = 0; v < p.Positions.Length; v++)
                    {
                        sp[vo + v] = p.Positions[v];
                        if (p.Weights == null) { sbi[vo + v] = new int4(-1, -1, -1, -1); continue; }
                        var w = p.Weights[v];
                        sbi[vo + v] = new int4(M(w.boneIndex0), M(w.boneIndex1), M(w.boneIndex2), M(w.boneIndex3));
                        sbw[vo + v] = new float4(w.weight0, w.weight1, w.weight2, w.weight3);
                    }
                    for (int k = 0; k < p.Indices.Length; k++) si[io + k] = vo + p.Indices[k];
                    vo += p.Positions.Length;
                    io += p.Indices.Length;
                }
                WorldNow(pos);
                var src = new ClothWeightsSource { Positions = sp, Indices = si, BoneIndex = sbi, BoneWeight = sbw };
                // one result per render vertex (the garment re-painted from itself: each render vertex is its own source vertex, so welded vertices keep
                // their own weights); a render vertex left without an influence keeps its old influences, carried into this re-paint's bone table by
                // their bones
                bool self = source == ClothReference.Original && total == nv;
                for (int v = 0; v < nv; v++) own[v] = self ? v : -1;
                var res = ClothWeights.TransferPerVertex(g, pos, src, Values.WeightReach, indices, own, boneIndex, boneWeight, oi, ow, status);
                // the kept vertices' acting influences in the new table (before its size is read: a bone of an earlier re-paint they use is appended
                // again; one that does not map is dropped and the rest renormalised; none left: the source garment's own weights)
                var kbi = new int4[nv];
                var kbw = new float4[nv];
                var kDropped = new bool[nv];
                BoneWeight[] sourceWeights = null;
                for (int v = 0; v < nv; v++)
                {
                    if (status[v] != ClothWeights.Kept) continue;
                    int4 ai = boneIndex[v];
                    float4 aw = boneWeight[v];
                    int4 ki = int4.zero;
                    float4 kw = float4.zero;
                    float sum = 0f;
                    for (int s = 0; s < 4; s++)
                    {
                        int a = ai[s];
                        bool inSource = a >= 0 && a < sourceBones.Length;
                        if (!(aw[s] > 0f)) { ki[s] = inSource ? a : 0; continue; }
                        int ni = inSource ? a : bones != null && a >= 0 && a < bones.Length ? Map(bones[a]) : -1;
                        if (ni < 0) { kDropped[v] = true; continue; }
                        ki[s] = ni;
                        kw[s] = aw[s];
                        sum += aw[s];
                    }
                    if (kDropped[v])
                    {
                        if (sum > 0f) kw /= sum;
                        else
                        {
                            sourceWeights ??= Source ? Source.boneWeights : new BoneWeight[0];
                            if (v < sourceWeights.Length)
                            {
                                var w = sourceWeights[v];
                                ki = new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3);
                                kw = new float4(w.weight0, w.weight1, w.weight2, w.weight3);
                            }
                            else { ki = int4.zero; kw = new float4(1f, 0f, 0f, 0f); }
                        }
                    }
                    kbi[v] = ki;
                    kbw[v] = kw;
                }
                var rp = g.RenderToParticle;
                var nbi = new NativeArray<int4>(nv, Allocator.TempJob);
                var nbw = new NativeArray<float4>(nv, Allocator.TempJob);
                var skin = new NativeArray<float4x4>(target.Count, Allocator.TempJob);
                var refN = new NativeArray<float3>(np, Allocator.TempJob);
                var oP = new NativeArray<float3>(nv, Allocator.TempJob);
                var oN = new NativeArray<float3>(nv, Allocator.TempJob);
                var oT = new NativeArray<float4>(nv, Allocator.TempJob);
                var oS = new NativeArray<byte>(nv, Allocator.TempJob);
                try
                {
                    int changed = 0, changedBits = 0;
                    for (int v = 0; v < nv; v++)
                    {
                        bool keep = status[v] == ClothWeights.Kept;
                        nbi[v] = keep ? kbi[v] : oi[v];
                        nbw[v] = keep ? kbw[v] : ow[v];
                        // a kept vertex is on the same bones unless one of them was dropped (its indices are of another table)
                        if (keep ? kDropped[v] : WeightsDiffer(nbi[v], nbw[v], boneIndex[v], boneWeight[v])) changed++;
                        if (!nbi[v].Equals(boneIndex[v]) || !nbw[v].Equals(boneWeight[v])) changedBits++;
                    }
                    var bp = new Matrix4x4[target.Count];
                    for (int k = 0; k < sourceBindposes.Length && k < bp.Length; k++) bp[k] = sourceBindposes[k];
                    for (int k = 0; k < addedPoses.Count; k++) bp[sourceBones.Length + k] = addedPoses[k];
                    for (int k = 0; k < target.Count; k++) skin[k] = target[k] ? (float4x4)(target[k].localToWorldMatrix * bp[k]) : float4x4.zero;
                    // the bind positions that skin to the shape now with the new weights (the port's inversion)
                    ClothPorts.ParticleNormals(pos, g.Triangles, refN);
                    ClothPorts.WriteVertices(
                        new ClothVertexInput
                        {
                            RenderToParticle = rp, BoneIndex = nbi, BoneWeight = nbw, SkinMatrices = skin, X = pos,
                            RefNormal = refN, NowNormal = refN, SourcePosition = srcPos, BaseNormal = srcNormal, BaseTangent = srcTangent,
                        },
                        new ClothVertexOutput { Position = oP, Normal = oN, Tangent = oT, Singular = oS });
                    var d = drape != null ? drape.Clone() : new ClothDrape(torn != null ? sourceN : nv);
                    d.Frozen = FrozenNow();
                    if (d.Offsets == null || d.Offsets.Length != 3 * nv) d.Offsets = new float[3 * nv];
                    for (int v = 0; v < nv; v++)
                    {
                        d.Offsets[3 * v] = oP[v].x - srcPos[v].x;
                        d.Offsets[3 * v + 1] = oP[v].y - srcPos[v].y;
                        d.Offsets[3 * v + 2] = oP[v].z - srcPos[v].z;
                    }
                    d.BoneIndices = new ushort[4 * nv];
                    d.BoneWeights = new float[4 * nv];
                    for (int v = 0; v < nv; v++)
                    {
                        var bi = nbi[v];
                        var bw = nbw[v];
                        d.BoneIndices[4 * v] = (ushort)math.max(0, bi.x); d.BoneIndices[4 * v + 1] = (ushort)math.max(0, bi.y);
                        d.BoneIndices[4 * v + 2] = (ushort)math.max(0, bi.z); d.BoneIndices[4 * v + 3] = (ushort)math.max(0, bi.w);
                        d.BoneWeights[4 * v] = bw.x; d.BoneWeights[4 * v + 1] = bw.y; d.BoneWeights[4 * v + 2] = bw.z; d.BoneWeights[4 * v + 3] = bw.w;
                    }
                    d.AddedBones = new List<ClothAddedBone>();
                    for (int k = 0; k < added.Count; k++)
                        d.AddedBones.Add(new ClothAddedBone { Path = ClothReference.PathOf(Smr, added[k]) ?? "", BindPose = ClothReference.Floats(addedPoses[k]) });
                    if (torn != null && nv != sourceN)
                    {
                        // 7.3 (spec 8.11): the re-paint is of the n source vertices; the added ones follow their parents by the merge rule, their offsets
                        // decoded from section 6 (SetTornOffsets)
                        var full = d.Offsets;
                        Array.Resize(ref d.BoneIndices, 4 * sourceN);
                        Array.Resize(ref d.BoneWeights, 4 * sourceN);
                        if (d.Frozen != null && d.Frozen.Length > sourceN) Array.Resize(ref d.Frozen, sourceN);
                        d.Offsets = new float[3 * sourceN];
                        d.Tear = tornLog?.Clone();
                        var rel = new float[3 * d.AddedVertices];
                        for (int i = 0; i < rel.Length; i++) rel[i] = -0f;
                        if (drape?.TearOffsets != null) Array.Copy(drape.TearOffsets, rel, Math.Min(rel.Length, drape.TearOffsets.Length));
                        d.TearOffsets = rel;
                        if (d.Tear != null) ClothEdits.SetTornOffsets(d, full);
                        else Array.Copy(full, d.Offsets, 3 * sourceN);
                    }
                    return new DrapeWeights
                    {
                        Key = Key, Drape = d, Changed = changed, ChangedBits = changedBits, AddedBones = added.Count, Dropped = res.Dropped, Filled = res.Filled,
                        MeanDistance = (float)res.MeanDistance, MaxDistance = (float)res.MaxDistance, Source = source, Reference = reference,
                    };
                }
                finally { nbi.Dispose(); nbw.Dispose(); skin.Dispose(); refN.Dispose(); oP.Dispose(); oN.Dispose(); oT.Dispose(); oS.Dispose(); }
            }
            finally { sp.Dispose(); si.Dispose(); sbi.Dispose(); sbw.Dispose(); pos.Dispose(); own.Dispose(); oi.Dispose(); ow.Dispose(); status.Dispose(); }
        }

        /// <summary>Rebuilds the kernel objects from the entry as it is (a session's cancel: the drape, the frozen set and the multipliers back).</summary>
        public void Rebuild()
        {
            if (suspended) return;
            Build();
            ComposeFindings();
        }

        /// <summary>The grabs of the entry, on the particles where they are now.</summary>
        void SetGrabs(ClothPartEntry e)
        {
            grabFindings.Clear();
            if (Sim == null) return;
            for (int i = 0; i < grabs.Count; i++) Sim.Grabs.Release(grabs[i].kid, Sim.State);
            grabs.Clear();
            int kid = 1;
            var rp = Sim.Graph.RenderToParticle;
            foreach (var gr in e.AppliedGrabs())
            {
                if (gr.Vertex < 0 || gr.Vertex >= rp.Length) { grabFindings.Add(ClothFindings.Range + ": grab " + gr.Id + " names vertex " + gr.Vertex + " of " + rp.Length); continue; }
                grabs.Add((gr.Id, kid, gr.To, gr.Radius, gr.Compliance, gr.Vertex));
                Sim.Grabs.Add(kid, Sim.State, rp[gr.Vertex], gr.Radius, gr.Compliance);
                kid++;
            }
            MoveGrabs(true);
        }

        /// <summary>Every grab's target to where its point is now (<paramref name="hold"/>: from there, no move over the next step).</summary>
        public void MoveGrabs(bool hold)
        {
            if (Sim == null || grabs.Count == 0) return;
            foreach (var g in grabs)
            {
                // 7.3 (the lead's 09:19 (1)): a grab whose target is gone is inert: out of the solve until its target is back (then taken again where its centre is)
                bool inSolve = Sim.Grabs.Id.AsArray().IndexOf(g.kid) >= 0;
                if (!Owner.Part.PointOf(g.to, out Vector3 at))
                {
                    if (inSolve) Sim.Grabs.Release(g.kid, Sim.State);
                    continue;
                }
                if (!inSolve)
                {
                    var rpg = Sim.Graph.RenderToParticle;
                    if (g.vertex < 0 || g.vertex >= rpg.Length) continue;
                    Sim.Grabs.Add(g.kid, Sim.State, rpg[g.vertex], g.radius, g.compliance);
                }
                Sim.Grabs.MoveTo(g.kid, at);
            }
            if (hold) Sim.Grabs.Hold();
        }

        /// <summary>The grabs added again on the particles where they are now, their targets where they are now.</summary>
        public void RegrabHere() => RegrabHere(GrabPointsNow());

        /// <summary>
        /// The grabs added again on the particles where they are now (the start of a settle), each target at <paramref name="points"/>' entry
        /// (where it was at the settle's request; null: left where the grab was added).
        /// </summary>
        public void RegrabHere(Vector3?[] points)
        {
            if (Sim == null || grabs.Count == 0) return;
            var l = new List<(string, int, ClothPoint, float, float, int)>(grabs);
            for (int i = 0; i < l.Count; i++) Sim.Grabs.Release(l[i].Item2, Sim.State);
            var rp = Sim.Graph.RenderToParticle;
            // 7.3 (the lead's 09:19 (1)): a grab whose point does not resolve at the request (its target deleted or gone) is inert: not taken into the solve
            for (int i = 0; i < l.Count; i++)
                if (points == null || i >= points.Length || points[i].HasValue) Sim.Grabs.Add(l[i].Item2, Sim.State, rp[l[i].Item6], l[i].Item4, l[i].Item5);
            for (int i = 0; points != null && i < l.Count && i < points.Length; i++)
                if (points[i].HasValue) Sim.Grabs.MoveTo(l[i].Item2, points[i].Value);
        }

        /// <summary>Where each grab's target is now, in the grabs' order (null: its point is gone); a settle keeps them from its request.</summary>
        public Vector3?[] GrabPointsNow()
        {
            var a = new Vector3?[grabs.Count];
            for (int i = 0; i < grabs.Count; i++) a[i] = Owner.Part.PointOf(grabs[i].to, out Vector3 at) ? at : (Vector3?)null;
            return a;
        }

        void SetBroken(List<int> broken)
        {
            var s = Sim?.Seams;
            if (s == null) return;
            for (int i = 0; i < s.Count; i++) s.Broken[i] = 0;
            foreach (int i in broken) if (i >= 0 && i < s.Count) s.Broken[i] = 1;
        }

        /// <summary>The seams broken now, ascending (a settle's end writes them into the entry).</summary>
        public List<int> BrokenNow()
        {
            var l = new List<int>();
            var s = Sim?.Seams;
            if (s == null) return l;
            for (int i = 0; i < s.Count; i++) if (s.Broken[i] != 0) l.Add(i);
            return l;
        }

        /// <summary>True when the entry would change something of the instance (a value, the definition, the drape, the grabs, the broken seams, the mode).</summary>
        public bool Changes(ClothPartEntry e)
        {
            if (e.AppliedMode != Mode) return true;
            if ((e.Def ?? "-") + "|" + Sig(e.Values) != sigBuild || (e.Drape ?? "-") != sigDrape) return true;
            if (string.Join(";", e.AppliedGrabs().ConvertAllToStrings()) != sigGrabs) return true;
            return string.Join(",", e.Broken) != sigBroken;
        }

        /// <summary>A flush may have put another writer's mesh on the renderer: adopted (same vertex count) or the instance goes.</summary>
        public void CheckMesh()
        {
            if (suspended || !Smr || !Copy || Smr.sharedMesh == Copy) return;
            if (Readopt() && !IsLive) WriteRest();
        }

        // ------------------------------------------------------------ pose and solve inputs

        /// <summary>Anchors skinned with the matrices now (the drape's bind positions or the source's), no collider: a still instance's shape now.</summary>
        public void PoseNow()
        {
            if (Sim == null) return;
            ReadSkin();
            ClothSolver.SkinAnchors(Sim.Graph, bindPP, Skin, Sim.State.Anchor);
            NativeArray<float3>.Copy(Sim.State.Anchor, Sim.State.AnchorOut);
        }

        /// <summary>The anchors skinned now and moved out of the colliders (a settle's start, a live frame).</summary>
        public void Anchors(ClothCollision c, in ClothParams prm)
        {
            if (Sim == null) return;
            ReadSkin();
            Sim.SetAnchors(Skin, c, prm, bindPP);
        }

        /// <summary>The anchors skinned with <paramref name="skin"/> (the matrices of a settle's request) and moved out of the colliders.</summary>
        public void Anchors(ClothCollision c, in ClothParams prm, NativeArray<float4x4> skin)
        {
            if (Sim == null) return;
            Sim.SetAnchors(skin, c, prm, bindPP);
        }

        /// <summary>A still instance's particles at its drape as skinned with <paramref name="skin"/> (the matrices of a settle's request).</summary>
        public void StillHere(NativeArray<float4x4> skin)
        {
            if (Sim == null) return;
            ClothSolver.SkinAnchors(Sim.Graph, bindPP, skin, Sim.State.Anchor);
            NativeArray<float3>.Copy(Sim.State.Anchor, Sim.State.AnchorOut);
            AtAnchors();
        }

        /// <summary>A still instance's particles at its drape as skinned now (between settles the particles are not solved).</summary>
        public void StillHere()
        {
            if (Sim == null) return;
            PoseNow();
            AtAnchors();
        }

        void AtAnchors()
        {
            var s = Sim.State;
            NativeArray<float3>.Copy(s.Anchor, s.X);
            NativeArray<float3>.Copy(s.Anchor, s.P);
            NativeArray<float3>.Copy(s.Anchor, s.X0);
            for (int i = 0; i < s.Count; i++) s.V[i] = float3.zero;
        }

        /// <summary>The solve values of this instance (settle: the settle's self-collision rule).</summary>
        public ClothParams Params(ClothSceneValues sv, bool settle)
        {
            var p = ClothParams.Defaults;
            p.Substeps = sv.Substeps;
            p.StepDt = 1f / 60f;
            p.GravityScale = Values.GravityScale;
            p.Damping = Values.Damping;
            p.StretchCompliance = Values.StretchCompliance;
            p.StretchLimit = Values.StretchLimit;
            p.BendCompliance = Values.BendCompliance;
            p.SeamCompliance = Values.SeamCompliance;
            p.StaticFriction = Values.StaticFriction;
            p.KineticFriction = Values.KineticFriction;
            p.Thickness = Values.Thickness;
            p.ContactOffset = Values.Thickness * 0.5f;
            p.SkinOffset = sv.SkinOffset;
            p.LayerGap = Values.LayerGap;
            p.SelfCollision = Values.SelfCollides(settle);
            return p;
        }

        /// <summary>The jump's reset: particles at their anchors as skinned now (out of the colliders it last had), no velocity, nothing asleep.</summary>
        public void JumpReset(ClothCollision c, in ClothParams prm)
        {
            if (Sim == null) return;
            Anchors(c, prm);
            Sim.State.ResetToAnchors();
            Accum = 0f;
        }

        // ------------------------------------------------------------ the vertex port

        /// <summary>
        /// The particles into the copy: each render vertex's world position inverted by its blended skin matrix of <paramref name="skin"/> (the
        /// matrices the shape was solved with), normals and tangents turned from the source garment as skinned with them. Bounds grown.
        /// </summary>
        public void WritePort(NativeArray<float4x4> skin)
        {
            if (Sim == null || suspended || !Copy) return;
            if (Smr.sharedMesh != Copy)
            {
                bool settling = Settling;
                if (!Readopt()) return;
                // a swap under a settle cancelled it: its skin matrices (skin) are disposed and the rest shape is written
                if (settling && !Settling) return;
            }
            int nv = srcPos.Length, np = Sim.Graph.ParticleCount;
            var refN = new NativeArray<float3>(np, Allocator.TempJob);
            var nowN = new NativeArray<float3>(np, Allocator.TempJob);
            var srcW = new NativeArray<float3>(np, Allocator.TempJob);
            var oP = new NativeArray<float3>(nv, Allocator.TempJob);
            var oN = new NativeArray<float3>(nv, Allocator.TempJob);
            var oT = new NativeArray<float4>(nv, Allocator.TempJob);
            var oS = new NativeArray<byte>(nv, Allocator.TempJob);
            try
            {
                ClothSolver.SkinAnchors(Sim.Graph, Sim.Graph.BindPosition, skin, srcW);
                ClothPorts.ParticleNormals(srcW, Sim.Graph.Triangles, refN);
                ClothPorts.ParticleNormals(Sim.State.X, Sim.Graph.Triangles, nowN);
                SingularLast = ClothPorts.WriteVertices(
                    new ClothVertexInput
                    {
                        RenderToParticle = Sim.Graph.RenderToParticle, BoneIndex = boneIndex, BoneWeight = boneWeight, SkinMatrices = skin, X = Sim.State.X,
                        RefNormal = refN, NowNormal = nowN, SourcePosition = srcPos, BaseNormal = srcNormal, BaseTangent = srcTangent,
                    },
                    new ClothVertexOutput { Position = oP, Normal = oN, Tangent = oT, Singular = oS });
                Put(oP, oN, oT);
            }
            finally
            {
                refN.Dispose(); nowN.Dispose(); srcW.Dispose(); oP.Dispose(); oN.Dispose(); oT.Dispose(); oS.Dispose();
            }
        }

        /// <summary>The resting shape into the copy: the drape in bind space (or the source mesh as it is when undraped).</summary>
        public void WriteRest()
        {
            if (suspended || !Copy || Sim == null) return;
            if (Smr.sharedMesh != Copy && !Readopt()) return;
            int nv = srcPos.Length, np = Sim.Graph.ParticleCount;
            if (drapeOffsets == null)
            {
                // undraped: the source's attributes as they are (nothing to write while the copy still equals the source)
                if (written && WriteSource())
                {
                    PortWrites++;
                    written = false;
                }
                Smr.localBounds = sourceBounds;
                return;
            }
            var refN = new NativeArray<float3>(np, Allocator.TempJob);
            var nowN = new NativeArray<float3>(np, Allocator.TempJob);
            var oP = new NativeArray<float3>(nv, Allocator.TempJob);
            var oN = new NativeArray<float3>(nv, Allocator.TempJob);
            var oT = new NativeArray<float4>(nv, Allocator.TempJob);
            var oS = new NativeArray<byte>(nv, Allocator.TempJob);
            try
            {
                ClothPorts.ParticleNormals(Sim.Graph.BindPosition, Sim.Graph.Triangles, refN);
                ClothPorts.ParticleNormals(bindPP, Sim.Graph.Triangles, nowN);
                ClothPorts.WriteVertices(
                    new ClothVertexInput
                    {
                        RenderToParticle = Sim.Graph.RenderToParticle, BoneIndex = boneIndex, BoneWeight = boneWeight, SkinMatrices = identity, X = bindPP,
                        RefNormal = refN, NowNormal = nowN, SourcePosition = srcPos, BaseNormal = srcNormal, BaseTangent = srcTangent,
                    },
                    new ClothVertexOutput { Position = oP, Normal = oN, Tangent = oT, Singular = oS });
                for (int i = 0; i < nv; i++) oP[i] = srcPos[i] + new float3(drapeOffsets[3 * i], drapeOffsets[3 * i + 1], drapeOffsets[3 * i + 2]);
                Put(oP, oN, oT);
            }
            finally
            {
                refN.Dispose(); nowN.Dispose(); oP.Dispose(); oN.Dispose(); oT.Dispose(); oS.Dispose();
            }
        }

        void Put(NativeArray<float3> p, NativeArray<float3> n, NativeArray<float4> t)
        {
            ToList(p, posList);
            if (hasNormals) ToList(n, nrmList);
            if (hasTangents) ToList(t, tanList);
            if (copyDoubled) AppendBack();
            if (!ClothMeshes.Write(Copy, posList, hasNormals ? nrmList : null, hasTangents ? tanList : null)) return;
            PortWrites++;
            written = true;
            GrowBounds();
        }

        /// <summary>The renderer's bounds: the source's, grown to the shape written (in the root bone's space), never shrunk below the source's.</summary>
        void GrowBounds()
        {
            var b = sourceBounds;
            var space = Smr.rootBone ? Smr.rootBone : Smr.transform;
            var m = (float4x4)space.worldToLocalMatrix;
            if (Sim != null && Sim.State.X.Length > 0)
            {
                ClothPorts.Bounds(Sim.State.X, m, out float3 lo, out float3 hi);
                b.Encapsulate(new Bounds(((Vector3)(lo + hi)) * 0.5f, (Vector3)(hi - lo)));
            }
            Smr.localBounds = b;
        }

        /// <summary>A double-sided copy's back half from its front half (7.2): each back vertex 0.0002 units behind its front along the front's normal, the normal negated, the tangent's w negated.</summary>
        void AppendBack()
        {
            int n = posList.Count;
            for (int i = 0; i < n; i++)
            {
                var nv = hasNormals ? nrmList[i] : Vector3.zero;
                posList.Add(posList[i] - ClothMeshes.BackOffset * nv);
            }
            if (hasNormals) for (int i = 0; i < n; i++) nrmList.Add(-nrmList[i]);
            if (hasTangents) for (int i = 0; i < n; i++) { var tg = tanList[i]; tanList.Add(new Vector4(tg.x, tg.y, tg.z, -tg.w)); }
        }

        static List<Vector3> ToList(NativeArray<float3> a, List<Vector3> l)
        {
            l.Clear();
            if (l.Capacity < a.Length) l.Capacity = a.Length;
            for (int i = 0; i < a.Length; i++) l.Add(a[i]);
            return l;
        }

        static List<Vector4> ToList(NativeArray<float4> a, List<Vector4> l)
        {
            l.Clear();
            if (l.Capacity < a.Length) l.Capacity = a.Length;
            for (int i = 0; i < a.Length; i++) l.Add(a[i]);
            return l;
        }

        /// <summary>
        /// The drape of the shape written now with the drape's other sections kept (7.2): the frozen set as it stands (its render vertices' bind offsets those of
        /// the drape before, bit for bit), the re-painted weights, the added bones and unknown sections of the drape read. For a drape of offsets only this is
        /// <see cref="DrapeNow"/> (7.1's bytes).
        /// </summary>
        public ClothDrape DrapeKept()
        {
            if (torn != null) return TornDrapeKept();
            var d = DrapeNow();
            if (d == null) return null;
            var frozen = FrozenNow();
            // frozen particles' render vertices keep the bind offsets of the drape before, bit for bit (no world -> bind round trip; spec 7.4a)
            if (frozen != null)
            {
                var before = drape?.Offsets;
                bool has = before != null && before.Length == d.Offsets.Length;
                for (int v = 0; v < frozen.Length && 3 * v + 2 < d.Offsets.Length; v++)
                {
                    if (!frozen[v]) continue;
                    d.Offsets[3 * v] = has ? before[3 * v] : 0f;
                    d.Offsets[3 * v + 1] = has ? before[3 * v + 1] : 0f;
                    d.Offsets[3 * v + 2] = has ? before[3 * v + 2] : 0f;
                }
            }
            if (drape == null) { d.Frozen = frozen; return d; }
            var k = drape.Clone();
            k.Offsets = d.Offsets;
            k.Frozen = frozen;
            return k;
        }

        bool WriteSource()
        {
            ToList(srcPos, posList);
            if (hasNormals) ToList(srcNormal, nrmList);
            if (hasTangents) ToList(srcTangent, tanList);
            if (copyDoubled) AppendBack();
            return ClothMeshes.Write(Copy, posList, hasNormals ? nrmList : null, hasTangents ? tanList : null);
        }

        /// <summary>
        /// The drape of the shape written now: per render vertex, the copy's bind position minus the source's (exact floats). Null when nothing was written.
        /// A double-sided copy's front half is the drape (the back half follows it).
        /// </summary>
        public ClothDrape DrapeNow()
        {
            if (torn != null) return TornDrapeKept(false);
            if (!Copy) return null;
            var v = Copy.vertices;
            int nv = srcPos.Length;
            if (v.Length != nv && !(copyDoubled && v.Length == 2 * nv)) return null;
            var d = new ClothDrape(nv);
            for (int i = 0; i < nv; i++)
            {
                d.Offsets[3 * i] = v[i].x - srcPos[i].x;
                d.Offsets[3 * i + 1] = v[i].y - srcPos[i].y;
                d.Offsets[3 * i + 2] = v[i].z - srcPos[i].z;
            }
            return d;
        }

        /// <summary>
        /// The renderer shows another mesh (another writer swapped it): one of the same vertex count becomes the new source (the drape kept by vertex
        /// index, a new copy from it); another count drops the instance (cloth.meshChanged). True when the copy is on the renderer again.
        /// </summary>
        bool Readopt()
        {
            var now = Smr ? Smr.sharedMesh : null;
            if (!now || ClothMeshes.IsOwned(now)) return false;
            // as ClothChara.Sync: a settling instance is never rebuilt or dropped under its settle. The cancel writes each queued instance's rest
            // shape with Settling cleared, which comes back here and adopts or drops the swapped mesh (nothing is cancelled while the settle ends).
            if (Settling && Owner.CancelSettle(null) > 0) return Smr && Copy && Smr.sharedMesh == Copy;
            if (now.vertexCount != sourceN || !now.isReadable)
            {
                Owner.Part.MeshChanged(this, now.vertexCount);
                return false;
            }
            ClothMeshes.Destroy(Copy);
            Owner.Part.NoteSource(Smr, now);
            Source = now;
            ReadSource(now);
            Copy = ClothMeshes.Copy(now, IsLive);
            CopyChanged();
            written = false;
            Smr.sharedMesh = Copy;
            Adopted++;
            Build();
            ComposeFindings();
            return true;
        }

        /// <summary>Meshes of another writer adopted.</summary>
        public int Adopted { get; private set; }

        // ------------------------------------------------------------ suspend, off

        /// <summary>The source mesh back on the renderer for a while (a thumbnail, the Studio default pose); the copy kept.</summary>
        public void Suspend()
        {
            if (suspended) return;
            suspended = true;
            resumeBounds = sourceBounds;
            if (Smr && Smr.sharedMesh == Copy && Source) { resumeBounds = Smr.localBounds; Smr.sharedMesh = Source; Smr.localBounds = sourceBounds; }
            if (Smr && bonesReplaced) { Smr.bones = sourceBones; bonesReplaced = false; }
        }

        public void Resume()
        {
            if (!suspended) return;
            suspended = false;
            if (Smr && Copy && Smr.sharedMesh == Source)
            {
                Smr.sharedMesh = Copy;
                if (weightsActing) { Smr.bones = bones; bonesReplaced = true; }
                // the bounds of the last write (root-bone space) come back; a live instance regrows them at its next write
                Smr.localBounds = resumeBounds;
            }
        }

        public bool Suspended => suspended;

        /// <summary>(7.3a) The copy was replaced or re-topologised: its version moves and the owner's look follows in this frame (nothing for a character
        /// without tear state but one look of the block in the part's LateApply).</summary>
        void CopyChanged()
        {
            CopyVersion++;
            if (Owner != null) Owner.LookPending = true;
        }

        void DisposeSource()
        {
            DisposeVertexArrays();
            if (Skin.IsCreated) Skin.Dispose();
            if (identity.IsCreated) identity.Dispose();
        }

        void DisposeVertexArrays()
        {
            if (srcPos.IsCreated) srcPos.Dispose();
            if (srcNormal.IsCreated) srcNormal.Dispose();
            if (srcTangent.IsCreated) srcTangent.Dispose();
            if (boneIndex.IsCreated) boneIndex.Dispose();
            if (boneWeight.IsCreated) boneWeight.Dispose();
            if (indices.IsCreated) indices.Dispose();
        }

        /// <summary>Off: the source mesh back on the renderer with its bounds, the copy destroyed, the kernel objects freed.</summary>
        public void Dispose()
        {
            if (Smr && Copy && Smr.sharedMesh == Copy && Source)
            {
                Smr.sharedMesh = Source;
                Smr.localBounds = sourceBounds;
            }
            if (Smr && bonesReplaced) { Smr.bones = sourceBones; bonesReplaced = false; }
            Owner?.Part?.ForgetSource(Smr);   // a destroyed renderer's entry goes too
            ClothMeshes.Destroy(Copy);
            Copy = null;
            Sim?.Dispose();
            Sim = null;
            if (bindPP.IsCreated) bindPP.Dispose();
            DisposeSource();
        }

        public long Bytes => (Sim?.Bytes ?? 0) + (long)srcPos.Length * (12 + 12 + 16 + 16 + 16);

        // ------------------------------------------------------------ 7.3: the torn garment (spec 8.11)

        /// <summary>Steps 1-2: the drape's tear log replayed on the source; a log that does not replay leaves the garment untorn with its n offsets (cloth.tearMismatch).</summary>
        void SetTear()
        {
            if (drape == null || !drape.HasTear) { if (torn != null) LeaveTorn(); return; }
            var t = ClothTearLog.ReplayOf(drape, SourceArrays, out string code, out string why);
            if (t == null)
            {
                buildFindings.Add((code ?? ClothFindings.TearMismatch) + ": " + Key.Renderer + ": " + why);
                if (torn != null) LeaveTorn();
                drapeOffsets = drape.Offsets;
                return;
            }
            torn = t;
            tornLog = drape.Tear.Clone();
            drapeOffsets = ClothTearLog.TornOffsets(drape);
        }

        /// <summary>Back to the source's arrays and a copy of the source (a mend of every tear, a cancel of a session's first tear, a log that no longer replays).</summary>
        void LeaveTorn()
        {
            torn = null;
            tornLog = null;
            removedSource = null;
            tornSubCounts = null;
            pieces.Clear();
            drapeOffsets = drape?.Offsets;
            DisposeVertexArrays();
            ReadVertexArrays(Source);
            var old = Copy;
            Copy = ClothMeshes.Copy(Source, IsLive);
            CopyChanged();
            if (Smr && Smr.sharedMesh == old) Smr.sharedMesh = Copy;
            ClothMeshes.Destroy(old);
            copyDoubled = false;
            written = false;
            topologySig = SourceShape;
        }

        /// <summary>Steps 3-4: the definition's removed triangles by source parent, the torn arrays as the instance's, a copy of them (double-sided: 2m).</summary>
        void ApplyTornShape()
        {
            var fl = new FindingList();
            removedSource = Definition?.RemovedFor(sourceT, fl, Key.Part + " " + Key.Renderer);
            foreach (var f in fl) buildFindings.Add(f.Code + ": " + f.Message);
            removed = null;
            var a = torn.ToArrays(removedSource);
            SetTornArrays(a, null);
            ApplyWeights();
            bool doubled = Values.DoubleSided;
            if (doubled && Source.blendShapeCount > 0)
            {
                buildFindings.Add(ClothFindings.Range + ": " + Key.Renderer + " has blend shapes, so it is not made double-sided");
                doubled = false;
            }
            NewTornCopy(a, doubled);
        }

        void NewTornCopy(ClothMeshArrays a, bool doubled)
        {
            var old = Copy;
            Copy = ClothMeshes.CopyArrays(Source, a, doubled, IsLive);
            CopyChanged();
            if (weightsActing) PutWeights(Copy);
            if (Smr && old && Smr.sharedMesh == old) Smr.sharedMesh = Copy;
            ClothMeshes.Destroy(old);
            copyDoubled = doubled;
            written = true;
            topologySig = "torn";
        }

        /// <summary>
        /// The torn arrays as the instance's per-vertex arrays: positions, normals, tangents as S's replay gives them; the four weights of a source vertex as the
        /// source mesh's (7.2's reading), of an added vertex its merged ones (the torn arrays'; <paramref name="acting"/>: the acting re-painted weights merged).
        /// </summary>
        void SetTornArrays(ClothMeshArrays a, (int4[] bi, float4[] bw)? acting)
        {
            int m = a.VertexCount, n0 = sourceN;
            var sbw = Source.boneWeights;
            DisposeVertexArrays();
            srcPos = new NativeArray<float3>(m, Allocator.Persistent);
            srcNormal = new NativeArray<float3>(m, Allocator.Persistent);
            srcTangent = new NativeArray<float4>(m, Allocator.Persistent);
            boneIndex = new NativeArray<int4>(m, Allocator.Persistent);
            boneWeight = new NativeArray<float4>(m, Allocator.Persistent);
            var start = new int[m + 1];
            if (a.BonesPerVertex != null) for (int v = 0; v < m; v++) start[v + 1] = start[v] + a.BonesPerVertex[v];
            for (int v = 0; v < m; v++)
            {
                srcPos[v] = new float3(a.Positions[3 * v], a.Positions[3 * v + 1], a.Positions[3 * v + 2]);
                srcNormal[v] = a.Normals != null ? new float3(a.Normals[3 * v], a.Normals[3 * v + 1], a.Normals[3 * v + 2]) : float3.zero;
                srcTangent[v] = a.Tangents != null ? new float4(a.Tangents[4 * v], a.Tangents[4 * v + 1], a.Tangents[4 * v + 2], a.Tangents[4 * v + 3]) : float4.zero;
                if (acting.HasValue && v < acting.Value.bi.Length) { boneIndex[v] = acting.Value.bi[v]; boneWeight[v] = acting.Value.bw[v]; continue; }
                if (v < n0)
                {
                    if (sbw.Length == n0)
                    {
                        var w = sbw[v];
                        boneIndex[v] = new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3);
                        boneWeight[v] = new float4(w.weight0, w.weight1, w.weight2, w.weight3);
                    }
                    continue;
                }
                if (a.BonesPerVertex == null) continue;
                var bi = int4.zero;
                var bwv = float4.zero;
                int cnt = Math.Min(4, (int)a.BonesPerVertex[v]);
                for (int k = 0; k < cnt; k++) { bi[k] = a.BoneIndices[start[v] + k]; bwv[k] = a.BoneWeights[start[v] + k]; }
                boneIndex[v] = bi;
                boneWeight[v] = bwv;
            }
            var all = new List<int>();
            tornSubCounts = new int[a.SubMeshes.Count];
            for (int s = 0; s < a.SubMeshes.Count; s++) { all.AddRange(a.SubMeshes[s]); tornSubCounts[s] = a.SubMeshes[s].Length / 3; }
            indices = new NativeArray<int>(all.ToArray(), Allocator.Persistent);
        }

        /// <summary>The definition's pin multipliers over the torn vertices: an added vertex takes its root source vertex's.</summary>
        byte[] TornMultipliers(byte[] src)
        {
            int m = srcPos.Length;
            var r = new byte[m];
            for (int v = 0; v < m; v++)
            {
                int k = v < sourceN ? v : torn.RootOf(v);
                r[v] = src != null && k < src.Length ? src[k] : ClothBlobs.DefaultMultiplier;
            }
            return r;
        }

        /// <summary>Self-collision's rest-proximity exclusion distance in units of the part's thickness (spec 16.2, package K).</summary>
        const float SelfExcludeThicknesses = 1.5f;

        /// <summary>The graph build's options from the part's values; the rest-proximity exclusion 1.5 x its thickness.</summary>
        ClothBuildOptions GraphOptions()
        {
            var o = ClothBuildOptions.Defaults;
            o.SeamWeld = Values.SeamWeld;
            o.InnerFaces = Values.InnerFaces;
            o.IslandAttach = Values.IslandAttach;
            o.SelfExcludeDistance = SelfExcludeThicknesses * Values.Thickness;
            return o;
        }

        /// <summary>The untorn graph (the source's arrays and kept triangles at this pose, the build's options): its particles, attachments and garment component.</summary>
        ClothSourceGraph SourceGraphFor(in ClothBuildOptions opt)
        {
            string sig = (opt.SeamWeld ? "w" : "-") + (opt.InnerFaces ? "i" : "-") + (opt.IslandAttach ? "a" : "-") + "|" + RemovedSig(removedSource);
            if (sourceGraph != null && sourceGraph.Sig == sig) return sourceGraph;
            var sa = SourceArrays;
            var idx = new List<int>();
            int t0 = 0;
            foreach (var sm in sa.SubMeshes)
            {
                for (int j = 0; j + 2 < sm.Length; j += 3)
                {
                    int id = t0 + j / 3;
                    if (removedSource != null && id < removedSource.Length && removedSource[id]) continue;
                    idx.Add(sm[j]); idx.Add(sm[j + 1]); idx.Add(sm[j + 2]);
                }
                t0 += sm.Length / 3;
            }
            var ia = new NativeArray<int>(idx.ToArray(), Allocator.TempJob);
            try
            {
                var md = new ClothMeshData
                {
                    Vertices = srcPos.GetSubArray(0, sourceN), Indices = ia, BoneIndex = boneIndex.GetSubArray(0, sourceN), BoneWeight = boneWeight.GetSubArray(0, sourceN),
                    SkinMatrices = Skin,
                };
                using (var g = ClothGraph.Build(md, opt)) sourceGraph = ClothTopology.SourceGraphOf(g, sig);
            }
            finally { ia.Dispose(); }
            return sourceGraph;
        }

        /// <summary>Spec 8.6: the pieces of the torn graph detached (no max distance, never pinned; K's Detach after the max distances are set).</summary>
        void DetachPieces()
        {
            pieces.Clear();
            if (torn == null || Sim == null) return;
            pieces.AddRange(ClothTopology.PiecesOf(Sim.Graph, sourceGraph, torn));
            foreach (var set in pieces) foreach (int p in set) Sim.State.Detach(p);
        }

        /// <summary>The pieces as rows: particles and the copy's triangles (front faces) whose corners are all the piece's.</summary>
        internal List<DrapePiece> PieceRows()
        {
            var l = new List<DrapePiece>();
            if (Sim == null) return l;
            var rp = Sim.Graph.RenderToParticle;
            for (int k = 0; k < pieces.Count; k++)
            {
                var set = new HashSet<int>(pieces[k]);
                int tris = 0;
                for (int t = 0; t + 2 < indices.Length; t += 3)
                    if (set.Contains(rp[indices[t]]) && set.Contains(rp[indices[t + 1]]) && set.Contains(rp[indices[t + 2]])) tris++;
                l.Add(new DrapePiece { Index = k, Particles = pieces[k].Length, Triangles = tris });
            }
            return l;
        }

        /// <summary>The copy's offsets over the torn vertices now (the copy's bind positions minus the torn arrays'); null when the copy is not the torn one.</summary>
        float[] TornOffsetsNow()
        {
            if (!Copy) return null;
            var v = Copy.vertices;
            int m = srcPos.Length;
            if (v.Length != m && !(copyDoubled && v.Length == 2 * m)) return null;
            var o = new float[3 * m];
            for (int i = 0; i < m; i++)
            {
                o[3 * i] = v[i].x - srcPos[i].x;
                o[3 * i + 1] = v[i].y - srcPos[i].y;
                o[3 * i + 2] = v[i].z - srcPos[i].z;
            }
            return o;
        }

        /// <summary>
        /// A torn instance's drape (DrapeKept, DrapeNow): the drape read with the working log, its section 1 and section 6 from the copy now (ClothEdits.SetTornOffsets:
        /// the decoded values are what a load gives), the frozen render vertices' offsets those of the drape before (<paramref name="keepFrozen"/>), the first n
        /// frozen bits (an added vertex's follows its parent).
        /// </summary>
        ClothDrape TornDrapeKept(bool keepFrozen = true)
        {
            var off = TornOffsetsNow();
            if (off == null) return null;
            var frozen = keepFrozen ? FrozenNow() : null;
            if (frozen != null && drapeOffsets != null)
                for (int v = 0; v < frozen.Length && 3 * v + 2 < off.Length && 3 * v + 2 < drapeOffsets.Length; v++)
                {
                    if (!frozen[v]) continue;
                    off[3 * v] = drapeOffsets[3 * v]; off[3 * v + 1] = drapeOffsets[3 * v + 1]; off[3 * v + 2] = drapeOffsets[3 * v + 2];
                }
            var k = drape != null ? drape.Clone() : new ClothDrape(sourceN);
            k.Tear = tornLog?.Clone();
            k.TearKept.Clear();
            int added = k.AddedVertices;
            var rel = new float[3 * added];
            for (int i = 0; i < rel.Length; i++) rel[i] = -0f;
            if (drape?.Tear != null && drape.TearOffsets != null) Array.Copy(drape.TearOffsets, rel, Math.Min(rel.Length, drape.TearOffsets.Length));
            k.TearOffsets = rel;
            if (k.Offsets == null || k.Offsets.Length != 3 * sourceN) k.Offsets = new float[3 * sourceN];
            ClothEdits.SetTornOffsets(k, off);
            if (keepFrozen)
            {
                if (frozen == null) k.Frozen = null;
                else { var f = new bool[sourceN]; Array.Copy(frozen, f, Math.Min(sourceN, frozen.Length)); k.Frozen = f; }
            }
            if (k.Tear == null) { k.TearOffsets = null; }
            return k;
        }

        /// <summary>
        /// A session's operation (spec 8.2 "the instance after a split"): <paramref name="op"/> appended to the working log and applied to the working mesh (S's
        /// AppendTear, the one arithmetic); the torn arrays, a copy of them, the torn graph (its weld must give the particles the work gave), the state carried over
        /// (every particle keeps its position and values; a new one takes its parents' lerp, velocity 0; the work's positions after its open), the seams again with
        /// their rests and broken flags, the grabs as they are (their particles keep their ids), the pieces detached. Null, or why the operation was refused.
        /// </summary>
        internal string Retopo(ClothTearWork w, ClothTearOp op, bool merge = false)
        {
            if (Sim == null) return "no instance";
            if (torn == null)
            {
                var fl = new FindingList();
                removedSource = Definition?.RemovedFor(sourceT, fl, Key.Part + " " + Key.Renderer);
                torn = new ClothTornMesh(SourceArrays);
                tornLog = null;
                if (sourceGraph == null)
                {
                    SourceGraphFor(GraphOptions());
                }
            }
            if (merge && tornLog != null && tornLog.Operations.Count > 0)
            {
                // one gesture is one operation (the lead's rule 06:3x): its later splits join its operation, the working mesh replayed from the source
                var log2 = tornLog.Clone();
                var last = log2.Operations[log2.Operations.Count - 1];
                last.Vertices.AddRange(op.Vertices);
                last.Triangles.AddRange(op.Triangles.ConvertAll(c => c.Clone()));
                if (last.PathPoints + op.PathPoints <= ClothTearLog.MaxPathPoints)
                {
                    var path = new float[last.Path.Length + op.Path.Length];
                    Array.Copy(last.Path, path, last.Path.Length);
                    Array.Copy(op.Path, 0, path, last.Path.Length, op.Path.Length);
                    last.Path = path;
                }
                if (log2.AddedVertices > sourceN) return ClothFindings.Limit + ": the tears would add more than the garment's " + sourceN + " vertices";
                var m2 = new ClothTornMesh(SourceArrays);
                foreach (var o in log2.Operations)
                {
                    string w2 = m2.Apply(o);
                    if (w2 != null) return w2;
                }
                log2.Digest = m2.ComputeDigest();
                tornLog = log2;
                torn = m2;
            }
            else
            {
                var scratch = new ClothDrape(sourceN) { Tear = tornLog };
                int at = ClothEdits.AppendTear(scratch, op, torn, out string why);
                if (at < 0) return why ?? "the operation does not apply";
                tornLog = scratch.Tear;
            }
            int mOld = srcPos.Length;
            var oldG = Sim.Graph;
            var oldS = Sim.State;
            var oldSeams = Sim.Seams;
            // the acting weights of the added vertices: the re-painted ones merged (spec 8.11), else the torn arrays' (the source's merged)
            (int4[] bi, float4[] bw)? acting = null;
            if (weightsActing)
            {
                var bi = new int4[torn.VertexCount];
                var bw = new float4[torn.VertexCount];
                for (int v = 0; v < mOld; v++) { bi[v] = boneIndex[v]; bw[v] = boneWeight[v]; }
                var mb = new int[4];
                var mw = new double[4];
                for (int v = mOld; v < bi.Length; v++)
                {
                    var pv = torn.ParentsOf(v);
                    if (pv.IsSplit) { bi[v] = bi[pv.A]; bw[v] = bw[pv.A]; continue; }
                    var ia = new[] { bi[pv.A].x, bi[pv.A].y, bi[pv.A].z, bi[pv.A].w };
                    var wa = new[] { bw[pv.A].x, bw[pv.A].y, bw[pv.A].z, bw[pv.A].w };
                    var ib = new[] { bi[pv.B].x, bi[pv.B].y, bi[pv.B].z, bi[pv.B].w };
                    var wb = new[] { bw[pv.B].x, bw[pv.B].y, bw[pv.B].z, bw[pv.B].w };
                    int c = ClothTearLog.Merge(ia, wa, 0, 4, ib, wb, 0, 4, pv.T, mb, mw);
                    double sum = 0;
                    for (int k = 0; k < c; k++) sum += mw[k];
                    var ri = int4.zero;
                    var rw = float4.zero;
                    for (int k = 0; k < c && sum > 0; k++) { ri[k] = mb[k]; rw[k] = (float)(mw[k] / sum); }
                    bi[v] = ri; bw[v] = rw;
                }
                acting = (bi, bw);
            }
            var a = torn.ToArrays(removedSource);
            SetTornArrays(a, acting);
            // the drape's offsets of the new vertices: their parents' lerp (section 6 at -0 until the commit)
            if (drapeOffsets != null && drapeOffsets.Length == 3 * mOld)
            {
                var o = new float[3 * srcPos.Length];
                Array.Copy(drapeOffsets, o, drapeOffsets.Length);
                for (int v = mOld; v < srcPos.Length; v++)
                {
                    var pv = torn.ParentsOf(v);
                    for (int c = 0; c < 3; c++) o[3 * v + c] = ClothTearLog.Lerp(o[3 * pv.A + c], o[3 * pv.B + c], pv.T, pv.IsSplit);
                }
                drapeOffsets = o;
            }
            NewTornCopy(a, copyDoubled);
            // the graph with the weld
            var opt2 = GraphOptions();
            var sg = SourceGraphFor(opt2);
            var weldArr = ClothTopology.WeldOf(sg, tornLog, torn);
            for (int v = 0; v < weldArr.Length; v++)
                if (v >= w.R2P.Count || weldArr[v] != w.R2P[v]) throw new InvalidOperationException("the torn graph's weld gives vertex " + v + " particle " + weldArr[v] + ", the operation " + (v < w.R2P.Count ? w.R2P[v] : -1));
            var mesh = new ClothMeshData { Vertices = srcPos, Indices = indices, BoneIndex = boneIndex, BoneWeight = boneWeight, SkinMatrices = Skin };
            ClothGraph g;
            var weld = new NativeArray<int>(weldArr, Allocator.TempJob);
            var pairs = new NativeArray<int2>(sg.Attach, Allocator.TempJob);
            mesh.Weld = weld;
            mesh.AttachPairs = pairs;
            try { g = ClothGraph.Build(mesh, opt2); }
            finally { weld.Dispose(); pairs.Dispose(); }
            if (g.ParticleCount != w.Particles) { g.Dispose(); throw new InvalidOperationException("the torn graph has " + g.ParticleCount + " particles, the operation " + w.Particles); }
            // the reference: the work's positions (the rests of the edit solve come from the session's start shape)
            var refX = new NativeArray<float3>(g.ParticleCount, Allocator.TempJob);
            try { for (int k = 0; k < refX.Length; k++) refX[k] = w.X[k]; g.SetReference(refX); }
            finally { refX.Dispose(); }
            var s = new ClothState(g);
            ClothTopology.CarryState(oldS, s, g, oldG, w);
            // the seams again on the new graph (source vertices: the same particles), their rests and broken flags kept
            var seams = new List<ClothSeam>(Definition.AppliedSeams());
            ClothSeams ns;
            if (seams.Count > 0 && oldSeams != null && oldSeams.Count > 0)
            {
                var pairs2 = new int2[seams.Count];
                var brk = new float[seams.Count];
                var kind = new byte[seams.Count];
                for (int i = 0; i < seams.Count; i++)
                {
                    pairs2[i] = new int2(Mathf.Clamp(seams[i].A, 0, sourceN - 1), Mathf.Clamp(seams[i].B, 0, sourceN - 1));
                    brk[i] = seams[i].Break;
                    kind[i] = seams[i].Kind;
                }
                ns = ClothSeams.FromRenderPairs(g, pairs2, brk, kind);
                // kernel seam i is definition seam i (an inert slot keeps the index); a pair the split separated keeps its reference rest
                for (int i = 0; i < ns.Count && i < oldSeams.Count; i++)
                {
                    if (oldSeams.Pairs[i].x != oldSeams.Pairs[i].y) ns.Rest[i] = oldSeams.Rest[i];
                    ns.Broken[i] = oldSeams.Broken[i];
                }
            }
            else ns = ClothSeams.Empty(g.ParticleCount);
            Sim.Graph = g;
            Sim.State = s;
            Sim.Seams = ns;
            oldSeams?.Dispose();
            oldS.Dispose();
            oldG.Dispose();
            // the bind positions per particle (a new particle: its parents' lerp)
            if (bindPP.IsCreated)
            {
                var b = new NativeArray<float3>(g.ParticleCount, Allocator.Persistent);
                for (int k = 0; k < g.ParticleCount; k++)
                {
                    if (k < bindPP.Length) { b[k] = bindPP[k]; continue; }
                    var pp = w.Parents[k - w.BaseParticles];
                    b[k] = pp.b == pp.a ? b[pp.a] : b[pp.a] + (b[pp.b] - b[pp.a]) * pp.t;
                }
                bindPP.Dispose();
                bindPP = b;
            }
            // the pieces
            pieces.Clear();
            pieces.AddRange(ClothTopology.PiecesOf(g, sourceGraph, torn));
            foreach (var set in pieces) foreach (int p in set) if (!s.IsDetached(p)) s.Detach(p);
            return null;
        }

        /// <summary>(7.3) An operation's work on the instance as it stands: the working torn mesh (the source's when untorn), the triangles the definition
        /// removes, the particles' positions now.</summary>
        internal ClothTearWork NewWork() => new ClothTearWork(torn ?? new ClothTornMesh(SourceArrays), torn != null ? removedSource : removed, Sim.Graph.RenderToParticle, Sim.State.X);

        /// <summary>A render vertex's blended skin matrix of <paramref name="skin"/> (the weights as they act).</summary>
        internal float4x4 BlendAt(int v, NativeArray<float4x4> skin)
        {
            var m = float4x4.zero;
            int4 bi = boneIndex[v];
            float4 bw = boneWeight[v];
            for (int k = 0; k < 4; k++)
                if (bw[k] > 0f && bi[k] >= 0 && bi[k] < skin.Length) m += skin[bi[k]] * bw[k];
            return m;
        }

        /// <summary>A world point near render vertex <paramref name="v"/> in bind space (the path of the tear log, spec 8.8).</summary>
        internal float3 ToBind(int v, float3 world, NativeArray<float4x4> skin) => math.transform(math.inverse(BlendAt(v, skin)), world);

        /// <summary>A world direction at render vertex <paramref name="v"/> in bind space, unit (the pull of the tear log).</summary>
        internal float3 DirToBind(int v, float3 dir, NativeArray<float4x4> skin) => math.normalizesafe(math.rotate(math.inverse(BlendAt(v, skin)), dir));
    }

    internal static class ClothGrabText
    {
        public static IEnumerable<string> ConvertAllToStrings(this IEnumerable<ClothGrab> l)
        {
            foreach (var g in l)
                yield return g.Id + "@" + g.Vertex + "r" + g.Radius.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "c" +
                             g.Compliance.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ">" + PointText(g.To);
        }

        static string PointText(ClothPoint p)
        {
            if (p == null) return "-";
            if (p.At is Vec3 a) return "[" + a.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," + a.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," +
                                       a.Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "]";
            return p.Key + "/" + p.Bone + "/" + p.Offset.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," +
                   p.Offset.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," + p.Offset.Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
