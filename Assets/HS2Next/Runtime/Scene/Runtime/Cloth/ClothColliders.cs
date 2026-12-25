// What a cloth or chain instance collides with besides its own garment, read where it stands when the solve reads it:
//   the posed body       still settles: the body's distance field (ClothChara); live solves: the shapes fitted to the body, one per part of the
//                        ragdoll's 16-part table (a capsule from the part's bone to its child part's bone; the hands and feet to a point at the
//                        part's length along its vertices; a sphere for the head) and a sphere per breast on the bust bones. A radius is the
//                        median distance to the capsule's axis of the body vertices whose largest weight is on a bone under that part (not under
//                        a child part), computed at the build and after a body-shape flush.
//   a ragdoll body       its PhysX colliders replace the fitted shapes in live solves, read with the part's transform at every solve (one way)
//   other characters     within 1 unit of an instance's bounds, as their fitted shapes (the scene value others)
//   items                obstacles of the scene block: the oriented box of the item's renderers' bounds in its own frame, or the field of its readable
//                        meshes moved rigidly with it (an unreadable mesh falls to the box, cloth.meshUnreadable)
//   plugins              the colliders of the Api (one way), every instance of the scene; a collider whose followed transform is gone rests
// Shapes keep their pose of the previous solve, so a moving shape carries a resting particle by friction.
using System;
using System.Collections.Generic;
using HS2Next.ClothKernel;
using HS2Next.Save;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>The shapes fitted to one character's body: made at the build, refitted after a body-shape flush.</summary>
    public sealed class ClothBodyFit
    {
        public sealed class Shape
        {
            public string Key;
            public Transform A, B;
            /// <summary>A leaf capsule's end (A's space) when B is null; a sphere's centre (A's space).</summary>
            public Vector3 LocalEnd;
            public bool Sphere;
            public float Radius;
            public int Vertices;
        }

        public readonly List<Shape> Shapes = new List<Shape>();
        public string Info = "";

        static readonly Dictionary<string, string> childOf = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["pelvis"] = "abdomen", ["abdomen"] = "chest", ["chest"] = "head",
            ["upperarm_L"] = "forearm_L", ["upperarm_R"] = "forearm_R", ["forearm_L"] = "hand_L", ["forearm_R"] = "hand_R",
            ["thigh_L"] = "shin_L", ["thigh_R"] = "shin_R", ["shin_L"] = "foot_L", ["shin_R"] = "foot_R",
        };

        /// <summary>Fits the shapes to the body as it stands now; null when the character has no body renderer or no part bones.</summary>
        public static ClothBodyFit Make(CharaRealization r)
        {
            var ctx = r?.Context;
            var body = ctx?.BodyRenderer;
            if (body == null || ctx.BodyBones == null) return null;
            var parts = RagdollParts.All;
            var partBone = new Transform[parts.Count];
            var partOf = new Dictionary<Transform, int>();
            for (int i = 0; i < parts.Count; i++)
                if (ctx.BodyBones.TryGetValue(parts[i].Bone, out var t) && t) { partBone[i] = t; partOf[t] = i; }
            if (partBone[0] == null) return null;
            var points = new List<Vector3>[parts.Count];
            for (int i = 0; i < points.Length; i++) points[i] = new List<Vector3>();
            var muneL = new List<Vector3>();
            var muneR = new List<Vector3>();
            ctx.BodyBones.TryGetValue("cf_J_Mune00_L", out var mL);
            ctx.BodyBones.TryGetValue("cf_J_Mune00_R", out var mR);
            var head = ctx.Head ? FindHead(ctx.Head) : null;
            foreach (var smr in head ? new[] { body, head } : new[] { body })
            {
                var m = smr.sharedMesh;
                if (!m || !m.isReadable) continue;
                var v = m.vertices;
                var bw = m.boneWeights;
                var bp = m.bindposes;
                var bones = smr.bones;
                if (bw.Length != v.Length) continue;
                var mats = new Matrix4x4[bp.Length];
                for (int k = 0; k < bp.Length; k++) mats[k] = k < bones.Length && bones[k] ? bones[k].localToWorldMatrix * bp[k] : Matrix4x4.zero;
                var owner = new int[bones.Length];
                var mune = new int[bones.Length];
                for (int k = 0; k < bones.Length; k++)
                {
                    owner[k] = -1;
                    for (var t = bones[k]; t; t = t.parent)
                    {
                        if (mL && t == mL) mune[k] = 1;
                        else if (mR && t == mR) mune[k] = 2;
                        if (partOf.TryGetValue(t, out int pi)) { owner[k] = pi; break; }
                    }
                }
                for (int i = 0; i < v.Length; i++)
                {
                    var w = bw[i];
                    int top = w.boneIndex0;
                    float tw = w.weight0;
                    if (w.weight1 > tw) { top = w.boneIndex1; tw = w.weight1; }
                    if (w.weight2 > tw) { top = w.boneIndex2; tw = w.weight2; }
                    if (w.weight3 > tw) { top = w.boneIndex3; }
                    if (top < 0 || top >= owner.Length || owner[top] < 0) continue;
                    Vector3 p = Skin(mats, w, v[i]);
                    points[owner[top]].Add(p);
                    if (mune[top] == 1) muneL.Add(p);
                    else if (mune[top] == 2) muneR.Add(p);
                }
            }
            var fit = new ClothBodyFit();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < parts.Count; i++)
            {
                var a = partBone[i];
                if (!a) continue;
                var s = new Shape { Key = parts[i].Key, A = a, Vertices = points[i].Count };
                if (parts[i].Key == RagdollParts.Head)
                {
                    s.Sphere = true;
                    Vector3 c = Centroid(points[i], a.position);
                    s.LocalEnd = a.InverseTransformPoint(c);
                    s.Radius = Median(points[i], c);
                }
                else if (childOf.TryGetValue(parts[i].Key, out string child) && partBone[RagdollParts.IndexOf(child)] is Transform b && b)
                {
                    s.B = b;
                    s.Radius = MedianRadius(points[i], a.position, b.position);
                }
                else
                {
                    // a leaf: along its vertices from the bone to the farthest of them
                    Vector3 c = Centroid(points[i], a.position);
                    Vector3 dir = c - a.position;
                    if (dir.sqrMagnitude < 1e-12f) dir = a.up;
                    dir.Normalize();
                    float len = 0f;
                    foreach (var p in points[i]) len = Mathf.Max(len, Vector3.Dot(p - a.position, dir));
                    len = Mathf.Clamp(len, 0.02f, 2f);
                    var end = a.position + dir * len;
                    s.LocalEnd = a.InverseTransformPoint(end);
                    s.Radius = MedianRadius(points[i], a.position, end);
                }
                if (!(s.Radius > 0f)) s.Radius = 0.05f;
                fit.Shapes.Add(s);
                sb.Append(s.Key).Append(' ').Append(s.Radius.ToString("F4", System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
            }
            foreach (var (pts, bone, key) in new[] { (muneL, "cf_J_Mune01_L", "breast_L"), (muneR, "cf_J_Mune01_R", "breast_R") })
            {
                if (pts.Count < 8) continue;
                if (!ctx.BodyBones.TryGetValue(bone, out var t) || !t) continue;
                var c = Centroid(pts, t.position);
                var s = new Shape { Key = key, A = t, Sphere = true, LocalEnd = t.InverseTransformPoint(c), Radius = Median(pts, c), Vertices = pts.Count };
                if (!(s.Radius > 0f)) continue;
                fit.Shapes.Add(s);
                sb.Append(key).Append(' ').Append(s.Radius.ToString("F4", System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
            }
            fit.Info = sb.ToString().TrimEnd();
            return fit;
        }

        static SkinnedMeshRenderer FindHead(GameObject head)
        {
            foreach (var s in head.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s.name == "o_head") return s;
            return null;
        }

        static Vector3 Skin(Matrix4x4[] m, BoneWeight w, Vector3 v)
        {
            Vector3 r = Vector3.zero;
            if (w.weight0 > 0f && w.boneIndex0 < m.Length) r += w.weight0 * m[w.boneIndex0].MultiplyPoint3x4(v);
            if (w.weight1 > 0f && w.boneIndex1 < m.Length) r += w.weight1 * m[w.boneIndex1].MultiplyPoint3x4(v);
            if (w.weight2 > 0f && w.boneIndex2 < m.Length) r += w.weight2 * m[w.boneIndex2].MultiplyPoint3x4(v);
            if (w.weight3 > 0f && w.boneIndex3 < m.Length) r += w.weight3 * m[w.boneIndex3].MultiplyPoint3x4(v);
            return r;
        }

        static Vector3 Centroid(List<Vector3> p, Vector3 fallback)
        {
            if (p.Count == 0) return fallback;
            double x = 0, y = 0, z = 0;
            foreach (var v in p) { x += v.x; y += v.y; z += v.z; }
            return new Vector3((float)(x / p.Count), (float)(y / p.Count), (float)(z / p.Count));
        }

        static float Median(List<Vector3> p, Vector3 c)
        {
            if (p.Count == 0) return 0f;
            var d = new float[p.Count];
            for (int i = 0; i < d.Length; i++) d[i] = Vector3.Distance(p[i], c);
            Array.Sort(d);
            return d[d.Length / 2];
        }

        static float MedianRadius(List<Vector3> p, Vector3 a, Vector3 b)
        {
            if (p.Count == 0) return 0f;
            var na = new NativeArray<float3>(p.Count, Allocator.TempJob);
            try
            {
                for (int i = 0; i < p.Count; i++) na[i] = p[i];
                return ClothFit.MedianRadius(na, a, b);
            }
            finally { na.Dispose(); }
        }

        /// <summary>The shapes where the bones stand now.</summary>
        public void AddTo(List<ClothShape> into, float mus, float muk)
        {
            foreach (var s in Shapes)
            {
                if (!s.A) continue;
                if (s.Sphere) { into.Add(ClothShape.MakeSphere(s.A.TransformPoint(s.LocalEnd), s.Radius, mus, muk)); continue; }
                Vector3 a = s.A.position, b = s.B ? s.B.position : s.A.TransformPoint(s.LocalEnd);
                into.Add(ClothShape.MakeCapsule(a, b, s.Radius, mus, muk));
            }
        }

        /// <summary>True when the world point lies inside one of the shapes as they stand now (the fit's report).</summary>
        public string Inside(Vector3 p)
        {
            foreach (var s in Shapes)
            {
                if (!s.A) continue;
                if (s.Sphere) { if (Vector3.Distance(p, s.A.TransformPoint(s.LocalEnd)) < s.Radius) return s.Key; continue; }
                Vector3 a = s.A.position, b = s.B ? s.B.position : s.A.TransformPoint(s.LocalEnd);
                Vector3 ab = b - a;
                float t = ab.sqrMagnitude > 1e-12f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                if (Vector3.Distance(p, a + t * ab) < s.Radius) return s.Key;
            }
            return null;
        }
    }

    /// <summary>The shapes of the colliders a character's instances meet, in a stable order, each with its pose of the previous solve.</summary>
    public static class ClothColliders
    {
        /// <summary>A ragdoll body's PhysX colliders as shapes, read with each part's transform now.</summary>
        public static void RagdollShapes(RagdollBody b, List<ClothShape> into, float mus, float muk)
        {
            if (b == null) return;
            foreach (var p in b.Parts)
            {
                var t = p.Tr;
                if (!t || p.Col == null) continue;
                float sc = Mathf.Abs(t.lossyScale.x);
                switch (p.Col)
                {
                    case CapsuleCollider c:
                    {
                        Vector3 axis = c.direction == 0 ? Vector3.right : c.direction == 2 ? Vector3.forward : Vector3.up;
                        float half = Mathf.Max(0f, c.height * 0.5f - c.radius);
                        Vector3 a = t.TransformPoint(c.center - axis * half), e = t.TransformPoint(c.center + axis * half);
                        into.Add(ClothShape.MakeCapsule(a, e, c.radius * sc, mus, muk));
                        break;
                    }
                    case BoxCollider bx:
                        into.Add(ClothShape.MakeBox(t.TransformPoint(bx.center), t.rotation, Vector3.Scale(bx.size * 0.5f, t.lossyScale), mus, muk));
                        break;
                    case SphereCollider s:
                        into.Add(ClothShape.MakeSphere(t.TransformPoint(s.center), s.radius * sc, mus, muk));
                        break;
                }
            }
        }

        /// <summary>A plugin collider as a shape now; false when it rests (its followed transform is gone) or is not a shape.</summary>
        public static bool ExtraShape(ClothExtraCollider c, out ClothShape s)
        {
            s = default;
            if (c == null) return false;
            var f = c.Follow;
            bool given = !ReferenceEquals(f, null);
            if (given && !f) return false;
            Vector3 centre = given ? f.TransformPoint(c.Center) : c.Center;
            Quaternion rot = given ? f.rotation : Quaternion.identity;
            float sc = given ? Mathf.Abs(f.lossyScale.x) : 1f;
            switch (c.Shape)
            {
                case 0:
                    s = ClothShape.MakeSphere(centre, c.Radius * sc, c.StaticFriction, c.KineticFriction);
                    return c.Radius > 0f;
                case 1:
                {
                    Vector3 axis = (given ? f.TransformDirection(c.Axis) : c.Axis);
                    if (axis.sqrMagnitude < 1e-12f) axis = Vector3.up;
                    axis.Normalize();
                    float half = c.Length * 0.5f * sc;
                    s = ClothShape.MakeCapsule(centre - axis * half, centre + axis * half, c.Radius * sc, c.StaticFriction, c.KineticFriction);
                    return c.Radius > 0f;
                }
                case 2:
                    s = ClothShape.MakeBox(centre, rot, (given ? Vector3.Scale(c.Size, f.lossyScale) : c.Size) * 0.5f, c.StaticFriction, c.KineticFriction);
                    return c.Size.x > 0f && c.Size.y > 0f && c.Size.z > 0f;
                default:
                    return false;
            }
        }

        /// <summary>An item's oriented box: its renderers' bounds in the item's own frame (centre in world, the item's rotation, half extents).</summary>
        public static bool ItemBox(Transform holder, out ClothShape s, float mus, float muk)
        {
            s = default;
            if (!holder) return false;
            holder.GetPositionAndRotation(out var at, out var rot);
            var toItem = Matrix4x4.TRS(at, rot, Vector3.one).inverse;
            var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var max = -min;
            bool any = false;
            foreach (var renderer in VisibilityApplier.OwnRenderers(holder))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                Bounds b;
                Transform space;
                if (renderer is SkinnedMeshRenderer sk) { b = sk.localBounds; space = sk.rootBone ? sk.rootBone : sk.transform; }
                else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh) { b = mf.sharedMesh.bounds; space = renderer.transform; }
                else continue;
                var e = b.extents;
                for (int k = 0; k < 8; k++)
                {
                    var c = b.center + new Vector3((k & 1) != 0 ? e.x : -e.x, (k & 2) != 0 ? e.y : -e.y, (k & 4) != 0 ? e.z : -e.z);
                    var w = toItem.MultiplyPoint3x4(space.TransformPoint(c));
                    min = Vector3.Min(min, w);
                    max = Vector3.Max(max, w);
                }
                any = true;
            }
            if (!any) return false;
            var centre = Matrix4x4.TRS(at, rot, Vector3.one).MultiplyPoint3x4((min + max) * 0.5f);
            s = ClothShape.MakeBox(centre, rot, Vector3.Max((max - min) * 0.5f, Vector3.one * 0.005f), mus, muk);
            return true;
        }

        /// <summary>The readable meshes of an item as field parts in the item's own frame (unscaled); <paramref name="unreadable"/> is set when a mesh cannot be read (the caller then falls back to the box).</summary>
        public static List<BodyFieldPart> ItemMeshParts(Transform holder, List<IDisposable> owned, out bool unreadable)
        {
            unreadable = false;
            var parts = new List<BodyFieldPart>();
            if (!holder) return parts;
            var toItem = Matrix4x4.TRS(holder.position, holder.rotation, Vector3.one).inverse;
            foreach (var renderer in VisibilityApplier.OwnRenderers(holder))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                Mesh m = null;
                Matrix4x4 toLocal;
                if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var mf)) { m = mf.sharedMesh; toLocal = toItem * renderer.transform.localToWorldMatrix; }
                else if (renderer is SkinnedMeshRenderer sk)
                {
                    m = sk.sharedMesh;
                    if (m && m.isReadable)
                    {
                        // a skinned item mesh: skinned on the CPU as it stands now, then in the item's frame
                        var bones = sk.bones; var bp = m.bindposes; var bw = m.boneWeights; var v = m.vertices;
                        var mats = new Matrix4x4[bp.Length];
                        for (int k = 0; k < bp.Length; k++) mats[k] = k < bones.Length && bones[k] ? toItem * bones[k].localToWorldMatrix * bp[k] : Matrix4x4.zero;
                        var world = new NativeArray<float3>(v.Length, Allocator.Persistent);
                        for (int i = 0; i < v.Length; i++)
                        {
                            var w = bw.Length == v.Length ? bw[i] : new BoneWeight { weight0 = 1f };
                            Vector3 r = Vector3.zero;
                            if (w.weight0 > 0f && w.boneIndex0 < mats.Length) r += w.weight0 * mats[w.boneIndex0].MultiplyPoint3x4(v[i]);
                            if (w.weight1 > 0f && w.boneIndex1 < mats.Length) r += w.weight1 * mats[w.boneIndex1].MultiplyPoint3x4(v[i]);
                            if (w.weight2 > 0f && w.boneIndex2 < mats.Length) r += w.weight2 * mats[w.boneIndex2].MultiplyPoint3x4(v[i]);
                            if (w.weight3 > 0f && w.boneIndex3 < mats.Length) r += w.weight3 * mats[w.boneIndex3].MultiplyPoint3x4(v[i]);
                            world[i] = r;
                        }
                        var idx = new NativeArray<int>(m.triangles, Allocator.Persistent);
                        owned.Add(world); owned.Add(idx);
                        parts.Add(new BodyFieldPart { Vertices = world, Indices = idx });
                    }
                    else if (m) unreadable = true;
                    continue;
                }
                else continue;
                if (!m) continue;
                if (!m.isReadable) { unreadable = true; continue; }
                var vv = m.vertices;
                var arr = new NativeArray<float3>(vv.Length, Allocator.Persistent);
                for (int i = 0; i < vv.Length; i++) arr[i] = toLocal.MultiplyPoint3x4(vv[i]);
                var ix = new NativeArray<int>(m.triangles, Allocator.Persistent);
                owned.Add(arr); owned.Add(ix);
                parts.Add(new BodyFieldPart { Vertices = arr, Indices = ix });
            }
            return parts;
        }

        /// <summary>A live collider's identity from frame to frame: its group, its owner (a node id, a plugin collider) and its index among that owner's shapes.</summary>
        public readonly struct ShapeKey : IEquatable<ShapeKey>
        {
            public const int Fit = 0, Ragdoll = 1, Other = 2, Obstacle = 3, Extra = 4;
            public readonly int Group;
            public readonly object Owner;
            public readonly int Index;

            public ShapeKey(int group, object owner, int index)
            {
                Group = group;
                Owner = owner;
                Index = index;
            }

            public bool Equals(ShapeKey o) => Group == o.Group && Index == o.Index && Equals(Owner, o.Owner);
            public override bool Equals(object obj) => obj is ShapeKey o && Equals(o);
            public override int GetHashCode() => (Group * 397 ^ Index) * 397 ^ (Owner?.GetHashCode() ?? 0);
        }

        /// <summary>
        /// Carries the previous solve's poses into the shapes of this one (by identity: group, owner and index, and the same kind), so a shape that moved
        /// carries a resting particle by friction; a shape without a previous entry keeps its pose as its previous one (no motion).
        /// <paramref name="keys"/> holds each shape's identity in the order of <paramref name="now"/>; <paramref name="last"/> becomes this solve's shapes.
        /// </summary>
        public static void KeepPrevious(List<ClothShape> now, List<ShapeKey> keys, Dictionary<ShapeKey, ClothShape> last)
        {
            for (int i = 0; i < now.Count; i++)
            {
                if (!last.TryGetValue(keys[i], out var p) || p.Kind != now[i].Kind) continue;
                var s = now[i];
                s.PrevCenter = p.Center;
                s.PrevRotation = p.Rotation;
                now[i] = s;
            }
            last.Clear();
            for (int i = 0; i < now.Count; i++) last[keys[i]] = now[i];
        }
    }
}
