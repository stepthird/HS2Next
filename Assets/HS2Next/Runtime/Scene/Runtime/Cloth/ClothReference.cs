// Garment operations the runtime computes for the ops to store (7.2):
//   flaps      the inner flaps of a still garment, classified from the request frame's pose and the field of that pose (the definition's section 5 is
//              the ops' to write); the run waits for the field when it is not ready
//   weights    a re-paint of a still garment's weights from the garment itself, the body, or a reference top or bottom (base-game rows found by name,
//              the lowest id; built hidden with the clothes loader's bone re-pointing onto the character's skeleton, skinned at the request frame and
//              destroyed in the same call): closest point within a reach and an angle, the rest filled from the neighbours (the kernel's transfer);
//              bones the garment lacks are appended with the bind pose of the request frame; the drape's bind positions are recomputed so the
//              garment keeps its shape at that pose; the ops store the drape (sections 3 and 4)
// Neither makes an edit or an entry.
using System;
using System.Collections.Generic;
using HS2Next.ClothKernel;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>The reference garments of a re-paint, and the bone paths and matrices of the drape's added bones.</summary>
    public static class ClothReference
    {
        /// <summary>The re-paint's sources.</summary>
        public const string Original = "original", Body = "body", Top = "top", Bottom = "bottom";
        public static readonly string[] Sources = { Original, Body, Top, Bottom };

        /// <summary>The reference rows by sex: (category, name) of the base game's catalogue (female 240 / 241, male 140 / 141).</summary>
        public static (int category, string name) RowName(bool male, string source)
        {
            bool top = source == Top;
            return male ? (top ? 140 : 141, top ? "Yシャツ(A)" : "裾おりパンツ") : (top ? 240 : 241, top ? "ジャージトップス" : "ジャージパンツ");
        }

        /// <summary>The source a part takes when none is named: bottom for a bottom, inner bottom, pantyhose, socks and shoes; top otherwise.</summary>
        public static string DefaultSource(string part)
        {
            string c = ClothPartKeys.Canonical(part) ?? part ?? "";
            foreach (var k in new[] { "clothes:bottom", "clothes:innerBottom", "clothes:pantyhose", "clothes:socks", "clothes:shoes" })
                if (string.Equals(c, ClothPartKeys.Canonical(k) ?? k, StringComparison.Ordinal)) return Bottom;
            return Top;
        }

        /// <summary>The base-game catalogue row of a reference (by name in its category, the lowest id); null when none.</summary>
        public static ListEntry Row(ContentCatalog catalog, bool male, string source)
        {
            if (catalog == null || (source != Top && source != Bottom)) return null;
            var (cat, name) = RowName(male, source);
            ListEntry best = null;
            foreach (var e in catalog.EntriesOf(cat))
            {
                if (e == null || !e.IsVanilla || e["Name"] != name) continue;
                if (best == null || e.Key.Id < best.Key.Id) best = e;
            }
            return best;
        }

        /// <summary>A bone of a drape's added bones by its path relative to the renderer's root bone ("" the root bone, "../" a parent); null when gone.</summary>
        public static Transform BoneAt(SkinnedMeshRenderer smr, string path)
        {
            if (!smr) return null;
            var t = smr.rootBone ? smr.rootBone : smr.transform;
            if (string.IsNullOrEmpty(path)) return t;
            foreach (var seg in path.Split('/'))
            {
                if (!t) return null;
                if (seg == "..") t = t.parent;
                else if (seg.Length > 0) t = t.Find(seg);
            }
            return t;
        }

        /// <summary>The path of <paramref name="bone"/> relative to the renderer's root bone ("../" for each step up to a common ancestor).</summary>
        public static string PathOf(SkinnedMeshRenderer smr, Transform bone)
        {
            var root = smr.rootBone ? smr.rootBone : smr.transform;
            var ups = new List<Transform>();
            for (var a = root; a; a = a.parent) ups.Add(a);
            var down = new List<string>();
            for (var b = bone; b; b = b.parent)
            {
                int k = ups.IndexOf(b);
                if (k >= 0)
                {
                    var parts = new List<string>();
                    for (int i = 0; i < k; i++) parts.Add("..");
                    for (int i = down.Count - 1; i >= 0; i--) parts.Add(down[i]);
                    return string.Join("/", parts);
                }
                down.Add(b.name);
            }
            return null;
        }

        /// <summary>A 4 x 4 matrix from 16 floats, column-major (m00, m10, m20, m30, m01, ...).</summary>
        public static Matrix4x4 Matrix(float[] m)
        {
            var r = new Matrix4x4();
            if (m == null || m.Length < 16) return Matrix4x4.identity;
            for (int i = 0; i < 16; i++) r[i] = m[i];
            return r;
        }

        /// <summary>16 floats, column-major, of a matrix.</summary>
        public static float[] Floats(Matrix4x4 m)
        {
            var a = new float[16];
            for (int i = 0; i < 16; i++) a[i] = m[i];
            return a;
        }

        /// <summary>One skinned mesh of a re-paint's source at the request frame: world positions, triangles, the source bones per vertex.</summary>
        public sealed class Part
        {
            public Vector3[] Positions;
            public int[] Indices;
            public BoneWeight[] Weights;
            public Transform[] Bones;
        }

        /// <summary>A renderer's mesh skinned on the CPU with its bones (or <paramref name="bones"/> when given) as they stand (4 weights), as a source part.</summary>
        public static Part Skinned(SkinnedMeshRenderer r, Mesh m, Transform[] bones = null)
        {
            var v = m.vertices;
            var bw = m.boneWeights;
            var bp = m.bindposes;
            var b = bones ?? r.bones;
            var mats = new Matrix4x4[bp.Length];
            for (int i = 0; i < bp.Length; i++) mats[i] = i < b.Length && b[i] ? b[i].localToWorldMatrix * bp[i] : Matrix4x4.zero;
            var o = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                if (bw.Length != v.Length) { o[i] = r.transform.TransformPoint(v[i]); continue; }
                var w = bw[i];
                var mm = new Matrix4x4();
                for (int k = 0; k < 16; k++)
                    mm[k] = w.weight0 * mats[w.boneIndex0][k] + w.weight1 * mats[w.boneIndex1][k] + w.weight2 * mats[w.boneIndex2][k] + w.weight3 * mats[w.boneIndex3][k];
                o[i] = mm.MultiplyPoint3x4(v[i]);
            }
            return new Part { Positions = o, Indices = m.triangles, Weights = bw.Length == v.Length ? bw : null, Bones = b };
        }

        /// <summary>
        /// The reference garment of <paramref name="row"/> built hidden on the character (the clothes loader's bone re-pointing onto its skeleton), its
        /// default renderers skinned now, then destroyed; null with <paramref name="why"/> when it cannot be built.
        /// </summary>
        internal static List<Part> BuildReference(CharaRealization r, ListEntry row, out string why)
        {
            why = null;
            var x = r?.Context?.Edit;
            if (x == null || x.Catalog == null) { why = "the character is not built"; return null; }
            string dk = x.DataKey(row);
            var prefab = x.Catalog.LoadAsset<GameObject>(row, "MainAB", dk);
            if (!prefab) { why = "the reference's prefab is not found (" + row.Key + ")"; return null; }
            // under an inactive holder: nothing of the reference wakes or draws
            var holder = new GameObject("cloth.reference") { hideFlags = HideFlags.HideAndDontSave };
            holder.SetActive(false);
            try
            {
                var go = Object.Instantiate(prefab, holder.transform, false);
                go.name = "cloth.reference";
                x.Rebind(go, x.Ctx.BodyBones, "cf_J_Root", x.Ctx.Hips);
                var parts = new List<Part>();
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!ActiveUnder(smr.transform, go.transform)) continue;
                    var m = smr.sharedMesh;
                    if (!m || !m.isReadable || m.vertexCount == 0) continue;
                    parts.Add(Skinned(smr, m));
                }
                if (parts.Count == 0) { why = "the reference has no readable skinned mesh (" + row.Key + ")"; return null; }
                return parts;
            }
            finally { Object.DestroyImmediate(holder); }
        }

        static bool ActiveUnder(Transform t, Transform top)
        {
            for (var a = t; a && a != top; a = a.parent) if (!a.gameObject.activeSelf) return false;
            return true;
        }
    }

    public sealed partial class ClothChara
    {
        // ------------------------------------------------------------ flaps (the run waits for the field of the request's pose)

        sealed class FlapsRequest
        {
            public DrapeRun Run;
            public ClothInstance Inst;
            public NativeArray<float4x4> Skin;
            public string Digest;
            public void Dispose() { if (Skin.IsCreated) Skin.Dispose(); }
        }

        readonly List<FlapsRequest> flaps = new List<FlapsRequest>();
        public bool FlapsPending => flaps.Count > 0;

        /// <summary>Classifies the inner flaps of a still instance from this frame's pose (see ClothPart.Flaps).</summary>
        public DrapeRun Flaps(ClothGarmentKey key)
        {
            var b = BusyNow();
            if (b != ClothBusy.None) return DrapeRun.Failed(CommandCodes.Busy, DrapeFindings.BusyTool + ": a " + (b == ClothBusy.Settle ? "settle" : b == ClothBusy.Resettle ? "re-settle" : "drape session") + " of " + NodeId + " is running");
            var inst = Instances.Find(x => x.Key.Equals(key));
            if (inst == null || inst.Sim == null) return DrapeRun.Failed(ClothPart.Unavailable, "no instance of " + key + " is built");
            if (inst.IsLive) return DrapeRun.Failed(CommandCodes.BadArgs, "a live garment's flaps are not classified; set mode still first");
            // 7.3 (spec 8.11, contract R15): the classifier works on the source's triangles; a torn garment's flaps are removed before tearing
            if (inst.IsTorn) return DrapeRun.Failed(CommandCodes.BadArgs, key.Renderer + " is torn: remove inner flaps before tearing, or mend its tears first");
            var sv = Part.SceneValues;
            var q = new FlapsRequest { Run = new DrapeRun(), Inst = inst, Digest = PoseDigest(sv.Voxel, sv.SkinOffset) };
            if (q.Digest == null) return DrapeRun.Failed(ClothPart.Unavailable, "this character has no body renderer to bake a field from");
            q.Skin = new NativeArray<float4x4>(inst.Skin.Length, Allocator.Persistent);
            try { inst.ReadSkin(q.Skin); }
            catch { q.Dispose(); throw; }
            if (FieldMatches(q.Digest)) { ClassifyNow(q, field); return q.Run; }
            ClothRun fr;
            try { fr = RequestField(sv.Voxel, sv.SkinOffset); }
            catch { q.Dispose(); throw; }
            if (fr.Done && fr.ErrorCode != null) { q.Dispose(); return DrapeRun.Failed(fr.ErrorCode, fr.Error); }
            flaps.Add(q);
            return q.Run;
        }

        /// <summary>The waiting classifications whose field is ready (the part's LateApply).</summary>
        public void AdvanceFlaps()
        {
            if (Baking) PollField();
            for (int i = flaps.Count - 1; i >= 0; i--)
            {
                var q = flaps[i];
                if (field != null && FieldMatches(q.Digest)) { flaps.RemoveAt(i); ClassifyNow(q, field); continue; }
                if (Baking) continue;
                flaps.RemoveAt(i);
                q.Dispose();
                q.Run.Finish(CommandCodes.Internal, "the field bake failed");
            }
        }

        void CancelFlaps(string why)
        {
            var l = new List<FlapsRequest>(flaps);
            flaps.Clear();
            foreach (var q in l) { q.Dispose(); q.Run.Finish(ClothPart.Unavailable, why); }
        }

        void ClassifyNow(FlapsRequest q, BodyField f)
        {
            try
            {
                var inst = q.Inst;
                if (inst.Sim == null || !Instances.Contains(inst)) { q.Run.Finish(ClothPart.Unavailable, "cancelled: the garment went"); return; }
                // 7.3 (spec 8.11, contract R15): a tear or a session that began while the classification waited for its field refuses it as the request would
                if (inst.IsTorn) { q.Run.Finish(CommandCodes.BadArgs, inst.Key.Renderer + " is torn: remove inner flaps before tearing, or mend its tears first"); return; }
                if (SessionSolves(inst)) { q.Run.Finish(CommandCodes.Busy, DrapeFindings.BusyTool + ": a drape session of " + NodeId + " is running"); return; }
                var g = inst.Sim.Graph;
                var pos = new NativeArray<float3>(g.ParticleCount, Allocator.TempJob);
                var idx = inst.SourceIndices;
                var removed = new NativeArray<byte>(idx.Length / 3, Allocator.TempJob);
                try
                {
                    inst.WorldAt(q.Skin, pos);
                    var r = ClothFlaps.Classify(g, idx, pos, inst.SourceNormals, inst.BoneIndex, inst.BoneWeight, q.Skin, f.Desc(), removed);
                    var d = new DrapeFlaps { Key = inst.Key, Triangles = r.Triangles, RemovedCount = r.Removed, TooMany = r.TooMany, Share = r.Share };
                    if (!r.TooMany)
                    {
                        d.Removed = new bool[removed.Length];
                        for (int t = 0; t < removed.Length; t++) d.Removed[t] = removed[t] != 0;
                    }
                    q.Run.Flaps = d;
                    if (r.TooMany) q.Run.Finish(CommandCodes.BadArgs, DrapeFindings.FlapsTooMany + ": " + Math.Round(r.Share * 100f, 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + " % of the triangles would go, so none is removed");
                    else q.Run.Finish();
                }
                finally { pos.Dispose(); removed.Dispose(); }
            }
            catch (Exception e)
            {
                q.Run.Finish(CommandCodes.Internal, "the flap classification failed: " + e.Message);
            }
            finally { q.Dispose(); }
        }

        // ------------------------------------------------------------ the weights' re-paint (synchronous)

        /// <summary>Re-paints a still instance's weights from <paramref name="source"/> at this frame (see ClothPart.RepaintWeights).</summary>
        public DrapeWeights RepaintWeights(ClothGarmentKey key, string source, out string code, out string error)
        {
            code = null; error = null;
            var b = BusyNow();
            if (b != ClothBusy.None) { code = CommandCodes.Busy; error = DrapeFindings.BusyTool + ": a cloth run of " + NodeId + " is going on"; return null; }
            var inst = Instances.Find(x => x.Key.Equals(key));
            if (inst == null || inst.Sim == null) { code = ClothPart.Unavailable; error = "no instance of " + key + " is built"; return null; }
            if (inst.IsLive) { code = CommandCodes.BadArgs; error = "a live garment is not re-painted; set mode still first"; return null; }
            source ??= ClothReference.DefaultSource(key.Part);
            if (Array.IndexOf(ClothReference.Sources, source) < 0) { code = CommandCodes.BadArgs; error = "source: " + string.Join(", ", ClothReference.Sources); return null; }
            var parts = new List<ClothReference.Part>();
            string reference = null;
            if (source == ClothReference.Original)
            {
                if (!inst.Source || !inst.Source.isReadable) { code = ClothPart.Unavailable; error = "the garment's own mesh cannot be read"; return null; }
                // the garment's own source mesh (no drape) skinned with its own source weights and source bones now
                var p = ClothReference.Skinned(inst.Smr, inst.Source, inst.SourceBones);
                parts.Add(p);
            }
            else if (source == ClothReference.Body)
            {
                foreach (var smr in BodyRenderers())
                {
                    var m = smr.sharedMesh;
                    if (!m || !m.isReadable) continue;
                    parts.Add(ClothReference.Skinned(smr, m));
                }
                if (parts.Count == 0) { code = ClothPart.Unavailable; error = "the body's mesh cannot be read"; return null; }
            }
            else
            {
                var row = ClothReference.Row(R?.Context?.Catalog, R?.Context?.IsMale ?? false, source);
                if (row == null)
                {
                    var (cat, name) = ClothReference.RowName(R?.Context?.IsMale ?? false, source);
                    code = CommandCodes.NotFound; error = DrapeFindings.ReferenceMissing + ": no base-game row \"" + name + "\" in category " + cat;
                    return null;
                }
                reference = row.Key.ToString();
                parts = ClothReference.BuildReference(R, row, out string why);
                if (parts == null) { code = CommandCodes.NotFound; error = DrapeFindings.ReferenceMissing + ": " + why; return null; }
            }
            return inst.Repaint(parts, source, reference, R);
        }
    }

    public sealed partial class ClothPart
    {
        /// <summary>
        /// Classifies the inner flaps of a still instance from the request frame's pose and the field of that pose (baked when not ready; the run waits).
        /// No edit: the ops store <see cref="DrapeFlaps.Removed"/> as the definition's section 5. Refused as a done run: unavailable (no instance), busy.
        /// </summary>
        public DrapeRun Flaps(string nodeId, ClothGarmentKey key)
        {
            var c = CharaOf(nodeId);
            if (c == null) return DrapeRun.Failed(Unavailable, "character " + nodeId + " has no cloth instance");
            return c.Flaps(key);
        }

        /// <summary>
        /// Re-paints a still instance's weights from <paramref name="source"/> (original, body, top, bottom) at this frame, synchronously; a reference garment is
        /// built hidden and destroyed in this call. No edit: the ops store <see cref="DrapeWeights.Drape"/>. Null with <paramref name="code"/> /
        /// <paramref name="error"/>: not_found (cloth.referenceMissing), unavailable (no instance), bad_args (a source that is none).
        /// </summary>
        public DrapeWeights RepaintWeights(string nodeId, ClothGarmentKey key, string source, out string code, out string error)
        {
            var c = CharaOf(nodeId);
            if (c == null) { code = Unavailable; error = "character " + nodeId + " has no cloth instance"; return null; }
            return c.RepaintWeights(key, source, out code, out error);
        }

        /// <summary>The catalogue row's item ref a reference source (top, bottom) takes for this character's sex; null when none is found.</summary>
        public string ReferenceOf(string nodeId, string source)
        {
            var r = rt?.FindChara(nodeId);
            if (r == null || r.Context == null) return null;
            return ClothReference.Row(r.Context.Catalog, r.Context.IsMale, source)?.Key.ToString();
        }
    }
}
