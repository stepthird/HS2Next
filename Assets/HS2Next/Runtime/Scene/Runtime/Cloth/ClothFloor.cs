// The floor under a character's cloth: a height patch from the map query the ragdoll's floor uses (a 0.1-unit grid over the instances' bounds plus 1 unit,
// queried at the start of a settle; for the live solve again when the character moved more than 0.5 units from the patch's centre, the floor mode
// changed, or the map changed: another map, the map finished loading, or the map moved and holds still again), a plane at the lowest foot bone less
// 0.01 units (scene value floor feet, and where the map gives no height), or none. Without a map and without a graphics device the query answers from
// meshes and colliders as it does for stains.
using System.Collections.Generic;
using HS2Next.Api.Unity;
using HS2Next.ClothKernel;
using HS2Next.Save;
using Unity.Mathematics;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    public sealed class ClothFloor
    {
        public const float Cell = 0.1f, Margin = 1f, Refresh = 0.5f;

        public string Mode = SceneClothWorld.FloorMap;
        public bool On;
        public Vector3 Centre;
        public float2 Origin;
        public int2 Dims;
        public float[] Heights;
        /// <summary>Where the heights came from: map, feet or none; and how many grid nodes the map answered.</summary>
        public string Source = "none";
        public int Answered;
        /// <summary>Patches built (tests).</summary>
        public int Reads;

        // the map the patch was built from (null: none loaded) and its pose then; the map's pose at the last look (MapChanged)
        MapStructure builtMap;
        Vector3 builtPos, builtRot, lastPos, lastRot;

        static MapStructure StructureOf(MapRealization m) => m != null && m.State == MapState.Loaded ? m.Structure : null;

        /// <summary>The lowest foot bone of a character less 0.01 units (feet), or NaN.</summary>
        public static float FeetOf(CharaRealization r)
        {
            var bones = r?.Context?.BodyBones;
            if (bones == null) return float.NaN;
            float y = float.PositiveInfinity;
            foreach (var n in new[] { "cf_J_Foot01_L", "cf_J_Foot01_R", "cf_J_Toes01_L", "cf_J_Toes01_R" })
                if (bones.TryGetValue(n, out var t) && t) y = Mathf.Min(y, t.position.y);
            return float.IsPositiveInfinity(y) ? float.NaN : y - 0.01f;
        }

        /// <summary>The patch for <paramref name="bounds"/> (world) by <paramref name="mode"/>.</summary>
        public void Build(SceneRuntime rt, CharaRealization r, Bounds bounds, string mode)
        {
            Reads++;
            var mr = rt?.GetPart<MapRealization>();
            builtMap = StructureOf(mr);
            if (mr != null)
            {
                builtPos = lastPos = mr.Pos;
                builtRot = lastRot = mr.Rot;
            }
            Mode = mode;
            On = false;
            Heights = null;
            Source = "none";
            Answered = 0;
            Centre = bounds.center;
            if (mode == SceneClothWorld.FloorNone) return;
            float feet = FeetOf(r);
            if (mode == SceneClothWorld.FloorMap)
            {
                var q = MapSurface.Of(rt);
                if (q.Loaded)
                {
                    var min = bounds.min - new Vector3(Margin, 0f, Margin);
                    var max = bounds.max + new Vector3(Margin, 0f, Margin);
                    int nx = Mathf.Clamp(Mathf.CeilToInt((max.x - min.x) / Cell) + 1, 2, 256);
                    int nz = Mathf.Clamp(Mathf.CeilToInt((max.z - min.z) / Cell) + 1, 2, 256);
                    var pts = new List<Vector3>(nx * nz);
                    float top = bounds.max.y + Margin;
                    for (int z = 0; z < nz; z++)
                        for (int x = 0; x < nx; x++) pts.Add(new Vector3(min.x + x * Cell, top, min.z + z * Cell));
                    var hits = new MapSurfaceHit[pts.Count];
                    q.Surfaces(pts, hits, 0f, bounds.size.y + 2f * Margin + 60f);
                    Heights = new float[pts.Count];
                    float fallback = float.IsNaN(feet) ? bounds.min.y - Margin : feet;
                    for (int i = 0; i < pts.Count; i++)
                    {
                        if (hits[i].Source != null) { Heights[i] = hits[i].Height; Answered++; }
                        else Heights[i] = fallback;
                    }
                    if (Answered > 0)
                    {
                        Origin = new float2(min.x, min.z);
                        Dims = new int2(nx, nz);
                        On = true;
                        Source = "map";
                        return;
                    }
                    Heights = null;
                }
            }
            if (float.IsNaN(feet)) return;
            Origin = new float2(-1e6f, -1e6f);
            Dims = new int2(1, 1);
            Heights = new[] { feet };
            On = true;
            Source = "feet";
        }

        /// <summary>
        /// The map under a map-mode patch changed since it was built: another map (or one that finished loading), or the map moved and holds still
        /// again (the ragdoll floor's rule: a moving map is read once, on the first look it stood still). Nothing while the map is busy. Called once a
        /// live frame.
        /// </summary>
        public bool MapChanged(SceneRuntime rt)
        {
            if (Mode != SceneClothWorld.FloorMap) return false;
            var mr = rt?.GetPart<MapRealization>();
            if (mr == null || mr.IsBusy) return false;
            var pos = mr.Pos;
            var rot = mr.Rot;
            bool still = pos.Equals(lastPos) && rot.Equals(lastRot);
            lastPos = pos;
            lastRot = rot;
            bool moved = !pos.Equals(builtPos) || !rot.Equals(builtRot);
            return !ReferenceEquals(StructureOf(mr), builtMap) || moved && still;
        }

        public void Apply(ClothCollision c)
        {
            c.ClearFloor();
            if (!On || Heights == null) return;
            if (Dims.x == 1 && Dims.y == 1) c.SetFloorPlane(Heights[0]);
            else c.SetFloor(Origin, Cell, Dims, Heights);
        }
    }
}
