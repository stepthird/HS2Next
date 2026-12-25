// The vertex port's meshes: a cloth instance draws through its renderer's own copy of the garment mesh, never through the shared mesh the renderer
// came with. Copy, CopyDoubleSided and CopyArrays make the copy (every attribute, submeshes, bind poses, weights; readable), SetTopology drops removed
// triangles, Write writes the vertices, Destroy destroys a copy; the cloth instance puts the copy on its renderer and the source back (ClothInstance,
// ClothPart.NoteSource). Every copy this class made is in Owned, and
// a write to a mesh outside Owned is refused and counted: a shared mesh is never written.
using System.Collections.Generic;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>The meshes cloth instances write: copies only.</summary>
    public static class ClothMeshes
    {
        static readonly HashSet<Mesh> owned = new HashSet<Mesh>();
        static long refused, writes;

        /// <summary>The copies made and not yet destroyed.</summary>
        public static IReadOnlyCollection<Mesh> Owned => owned;
        /// <summary>Writes refused because the mesh was not a copy of this class (since the process started).</summary>
        public static long Refused => refused;
        /// <summary>Writes done into copies (since the process started).</summary>
        public static long Writes => writes;

        /// <summary>True when <paramref name="m"/> is a copy this class made.</summary>
        public static bool IsOwned(Mesh m) => m && owned.Contains(m);

        /// <summary>A copy of <paramref name="source"/> (readable, every attribute), owned; dynamic for a mesh written every frame.</summary>
        public static Mesh Copy(Mesh source, bool dynamic)
        {
            var copy = Object.Instantiate(source);
            copy.name = source.name;
            copy.hideFlags = HideFlags.DontSave;
            if (dynamic) copy.MarkDynamic();
            owned.Add(copy);
            return copy;
        }

        /// <summary>Destroys a copy this class made (anything else is left alone).</summary>
        public static void Destroy(Mesh copy)
        {
            if (ReferenceEquals(copy, null)) return;
            owned.Remove(copy);
            if (copy) Object.DestroyImmediate(copy);
        }

        /// <summary>The gate of every write: false (and counted) for a mesh that is not an owned copy.</summary>
        public static bool MayWrite(Mesh m)
        {
            if (IsOwned(m)) { writes++; return true; }
            refused++;
            return false;
        }

        /// <summary>A double-sided copy's back vertex lies this far (units) behind its front vertex, against the front's normal (7.2).</summary>
        public const float BackOffset = 0.0002f;

        /// <summary>
        /// A double-sided copy of <paramref name="source"/> (7.2), owned: 2n vertices, vertex n + i = vertex i moved <see cref="BackOffset"/> against its
        /// normal with the normal negated and the tangent's w negated, every other attribute (UV sets, colours, bone weights) copied; bind poses and
        /// submeshes as the source's (the triangles are set by <see cref="SetTopology"/>); 32-bit indices when 2n passes 65,535.
        /// </summary>
        public static Mesh CopyDoubleSided(Mesh source, bool dynamic)
        {
            int n = source.vertexCount;
            var m = new Mesh { name = source.name, hideFlags = HideFlags.DontSave };
            m.indexFormat = 2 * n > 65535 ? IndexFormat.UInt32 : source.indexFormat;
            var v = source.vertices;
            var nr = source.normals;
            var tg = source.tangents;
            bool hasN = nr.Length == n, hasT = tg.Length == n;
            var v2 = new Vector3[2 * n];
            var n2 = hasN ? new Vector3[2 * n] : null;
            var t2 = hasT ? new Vector4[2 * n] : null;
            for (int i = 0; i < n; i++)
            {
                v2[i] = v[i];
                v2[n + i] = v[i] - BackOffset * (hasN ? nr[i] : Vector3.zero);
                if (hasN) { n2[i] = nr[i]; n2[n + i] = -nr[i]; }
                if (hasT) { t2[i] = tg[i]; t2[n + i] = new Vector4(tg[i].x, tg[i].y, tg[i].z, -tg[i].w); }
            }
            m.vertices = v2;
            if (hasN) m.normals = n2;
            if (hasT) m.tangents = t2;
            var uv = new List<Vector4>();
            for (int ch = 0; ch < 8; ch++)
            {
                uv.Clear();
                source.GetUVs(ch, uv);
                if (uv.Count != n) continue;
                for (int i = 0; i < n; i++) uv.Add(uv[i]);
                m.SetUVs(ch, uv);
            }
            var c = source.colors32;
            if (c.Length == n)
            {
                var c2 = new Color32[2 * n];
                for (int i = 0; i < n; i++) { c2[i] = c[i]; c2[n + i] = c[i]; }
                m.colors32 = c2;
            }
            var bpv = source.GetBonesPerVertex();
            var aw = source.GetAllBoneWeights();
            if (bpv.Length == n)
            {
                var bpv2 = new NativeArray<byte>(2 * n, Allocator.Temp);
                var aw2 = new NativeArray<BoneWeight1>(2 * aw.Length, Allocator.Temp);
                try
                {
                    for (int i = 0; i < n; i++) { bpv2[i] = bpv[i]; bpv2[n + i] = bpv[i]; }
                    for (int i = 0; i < aw.Length; i++) { aw2[i] = aw[i]; aw2[aw.Length + i] = aw[i]; }
                    m.SetBoneWeights(bpv2, aw2);
                }
                finally { bpv2.Dispose(); aw2.Dispose(); }
            }
            m.bindposes = source.bindposes;
            m.subMeshCount = source.subMeshCount;
            for (int s = 0; s < source.subMeshCount; s++) m.SetTriangles(source.GetTriangles(s), s, false);
            m.bounds = source.bounds;
            if (dynamic) m.MarkDynamic();
            owned.Add(m);
            return m;
        }

        /// <summary>
        /// The copy's triangles per submesh (7.2): the source's without those <paramref name="removed"/> flags (one per triangle over every submesh in
        /// submesh order; null keeps all), and with <paramref name="doubled"/> each kept triangle again on the back half, reversed. False (counted)
        /// for a mesh that is not an owned copy.
        /// </summary>
        public static bool SetTopology(Mesh copy, Mesh source, bool[] removed, bool doubled)
        {
            if (!MayWrite(copy)) return false;
            int n = source.vertexCount, t0 = 0;
            var l = new List<int>();
            for (int s = 0; s < source.subMeshCount; s++)
            {
                var tri = source.GetTriangles(s);
                int nt = tri.Length / 3;
                l.Clear();
                for (int j = 0; j < nt; j++)
                {
                    int id = t0 + j;
                    if (removed != null && id < removed.Length && removed[id]) continue;
                    l.Add(tri[3 * j]); l.Add(tri[3 * j + 1]); l.Add(tri[3 * j + 2]);
                }
                if (doubled)
                {
                    int kept = l.Count;
                    for (int j = 0; j < kept; j += 3) { l.Add(n + l[j]); l.Add(n + l[j + 2]); l.Add(n + l[j + 1]); }
                }
                copy.SetTriangles(l, s, false);
                t0 += nt;
            }
            return true;
        }

        /// <summary>
        /// (7.3) A copy of a torn garment's arrays, owned: the m vertices of <paramref name="a"/> with every attribute
        /// (positions, normals, tangents, UV sets as 7.2's copy sets them, colours, bone weights), the source's bind poses, one submesh per array submesh; with
        /// <paramref name="doubled"/> 2m vertices, the back half as <see cref="CopyDoubleSided"/> makes it and each submesh's triangles again reversed on it.
        /// 32-bit indices when the vertices pass 65,535. No blend shape (a torn copy has none).
        /// </summary>
        public static Mesh CopyArrays(Mesh source, ClothMeshArrays a, bool doubled, bool dynamic)
        {
            int n = a.VertexCount, total = doubled ? 2 * n : n;
            var m = new Mesh { name = source.name, hideFlags = HideFlags.DontSave };
            m.indexFormat = total > 65535 ? IndexFormat.UInt32 : source.indexFormat;
            bool hasN = a.Normals != null, hasT = a.Tangents != null;
            var v2 = new Vector3[total];
            var n2 = hasN ? new Vector3[total] : null;
            var t2 = hasT ? new Vector4[total] : null;
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3(a.Positions[3 * i], a.Positions[3 * i + 1], a.Positions[3 * i + 2]);
                var nr = hasN ? new Vector3(a.Normals[3 * i], a.Normals[3 * i + 1], a.Normals[3 * i + 2]) : Vector3.zero;
                v2[i] = p;
                if (hasN) n2[i] = nr;
                if (hasT) t2[i] = new Vector4(a.Tangents[4 * i], a.Tangents[4 * i + 1], a.Tangents[4 * i + 2], a.Tangents[4 * i + 3]);
                if (!doubled) continue;
                v2[n + i] = p - BackOffset * nr;
                if (hasN) n2[n + i] = -nr;
                if (hasT) t2[n + i] = new Vector4(t2[i].x, t2[i].y, t2[i].z, -t2[i].w);
            }
            m.vertices = v2;
            if (hasN) m.normals = n2;
            if (hasT) m.tangents = t2;
            var uv = new List<Vector4>(total);
            for (int ch = 0; ch < ClothMeshArrays.UvChannels; ch++)
            {
                int d = a.UvDims[ch];
                var f = a.Uvs[ch];
                if (d == 0 || f == null) continue;
                uv.Clear();
                for (int i = 0; i < n; i++)
                {
                    var q = Vector4.zero;
                    for (int k = 0; k < d && k < 4; k++) q[k] = f[d * i + k];
                    uv.Add(q);
                }
                if (doubled) for (int i = 0; i < n; i++) uv.Add(uv[i]);
                m.SetUVs(ch, uv);
            }
            if (a.Colors != null)
            {
                var c2 = new Color32[total];
                for (int i = 0; i < n; i++)
                {
                    c2[i] = new Color32(a.Colors[4 * i], a.Colors[4 * i + 1], a.Colors[4 * i + 2], a.Colors[4 * i + 3]);
                    if (doubled) c2[n + i] = c2[i];
                }
                m.colors32 = c2;
            }
            if (a.BonesPerVertex != null)
            {
                int w = a.BoneWeights.Length;
                var bpv2 = new NativeArray<byte>(total, Allocator.Temp);
                var aw2 = new NativeArray<BoneWeight1>(doubled ? 2 * w : w, Allocator.Temp);
                try
                {
                    for (int i = 0; i < n; i++) { bpv2[i] = a.BonesPerVertex[i]; if (doubled) bpv2[n + i] = a.BonesPerVertex[i]; }
                    for (int k = 0; k < w; k++)
                    {
                        var bw = new BoneWeight1 { boneIndex = a.BoneIndices[k], weight = a.BoneWeights[k] };
                        aw2[k] = bw;
                        if (doubled) aw2[w + k] = bw;
                    }
                    m.SetBoneWeights(bpv2, aw2);
                }
                finally { bpv2.Dispose(); aw2.Dispose(); }
            }
            m.bindposes = source.bindposes;
            m.subMeshCount = a.SubMeshes.Count;
            var l = new List<int>();
            for (int s = 0; s < a.SubMeshes.Count; s++)
            {
                l.Clear();
                l.AddRange(a.SubMeshes[s]);
                if (doubled)
                {
                    int kept = l.Count;
                    for (int j = 0; j < kept; j += 3) { l.Add(n + l[j]); l.Add(n + l[j + 2]); l.Add(n + l[j + 1]); }
                }
                m.SetTriangles(l, s, false);
            }
            m.RecalculateBounds();
            if (dynamic) m.MarkDynamic();
            owned.Add(m);
            return m;
        }

        /// <summary>Positions, normals and tangents into an owned copy; false (counted, nothing written) for any other mesh.</summary>
        public static bool Write(Mesh m, List<Vector3> positions, List<Vector3> normals, List<Vector4> tangents)
        {
            if (!MayWrite(m)) return false;
            m.SetVertices(positions);
            if (normals != null) m.SetNormals(normals);
            if (tangents != null) m.SetTangents(tangents);
            return true;
        }
    }
}
