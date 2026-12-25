// ClothTest: items as obstacles (EC8): the base game's cube as a box and as a mesh field holds the front of BR-Chan's draped top; in the live set a moved
// mesh obstacle passes its previous placement (none after a move beyond jumpDistance); an item without a readable mesh asked as a mesh obstacle acts as
// its box (cloth.meshUnreadable); a mesh too large for a field acts as its box (cloth.limit).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class ClothTest
{
    const string Cube = "illusion.hs2#400";

    static void Obstacle(Host h, string node, bool on, string shape)
    {
        var w = h.Rt.Model.Cloth?.Clone() ?? new SceneClothWorld();
        string why = ClothEdits.SetObstacle(w, node, on, shape, out _);
        if (why != null) { Check("the obstacle " + node, false, why); return; }
        var r = h.Session.Commands.Execute(new ClothWorldEditCommand(w.IsEmpty ? null : w), ExecuteOptions.NotRecorded);
        if (!r.Ok) Check("the scene's cloth block", false, r.Code + ": " + r.Message);
        h.Rt.ApplyNow();
    }

    static void Headless_G_Items()
    {
        if (!Want("EC8")) return;
        Group("EC8", "items: a box obstacle and a mesh obstacle each hold the front of a draped top; an unreadable mesh acts as its box", () =>
        {
            var h = NewHost();
            ClothPart.SettleFrameMs = 200;
            try
            {
                string br = BrChan(h);
                Idle(h, br);
                var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
                if (top == null) return;
                float3[] Settle()
                {
                    Edit(h, br, b => { ClothEdits.Reset(b.Find(top.Value)); return null; });
                    SettleNow(h, br, new[] { top.Value }, 200, ExecuteOptions.NotRecorded);
                    h.Rt.ApplyNow();
                    var i = Inst(h, br, top.Value);
                    i.StillHere();
                    return i.Sim.State.X.ToArray();
                }
                var free = Settle();
                // the box: in front of the hem's lowest tenth, reaching 0.08 units into it
                var hips = h.Rt.FindChara(br).Context.BodyBones["cf_J_Hips"];
                var fwd = Vector3.ProjectOnPlane(hips.forward, Vector3.up).normalized;
                float minY = free.Min(p => p.y), maxY = free.Max(p => p.y);
                var hem = free.Where(p => p.y < minY + 0.1f * (maxY - minY)).ToList();
                float front = hem.Max(p => Vector3.Dot((Vector3)(float3)p, fwd));
                var hc = new Vector3(hem.Average(p => p.x), 0f, hem.Average(p => p.z));
                var size = new Vector3(0.8f, 0.4f, 0.4f);
                var centre = hc + fwd * (front - Vector3.Dot(hc, fwd) - 0.08f + size.z * 0.5f);
                centre.y = minY + 0.05f - size.y * 0.5f + 0.15f;
                string cube = Key(h.Ok(new { cmd = "item.add", @ref = Cube }, "the cube"));
                h.Rt.ApplyNow();
                var holder = h.Rt.FindItem(cube).Holder;
                var native = ClothColliders.ItemBox(holder, out var nb, 0.7f, 0.6f) ? (Vector3)(nb.HalfExtents * 2f) : Vector3.one;
                var rs = h.Session.Set(cube, "transform.scale", new Vec3(size.x / native.x, size.y / native.y, size.z / native.z));
                if (!rs.Ok) Check("the cube's scale", false, rs.Code + ": " + rs.Message);
                var rot = Quaternion.LookRotation(fwd, Vector3.up).eulerAngles;
                h.Session.Set(cube, "transform.rot", new Vec3(rot.x, rot.y, rot.z));
                h.Session.Set(cube, "transform.pos", new Vec3(centre.x, centre.y, centre.z));
                h.Rt.ApplyNow();
                ClothColliders.ItemBox(holder, out var box, 0.7f, 0.6f);
                int Inside(float3[] x, float shrink)
                {
                    int n = 0;
                    var s = box; s.HalfExtents -= shrink;
                    foreach (var p in x) if (InsideShape(s, p)) n++;
                    return n;
                }
                // resting: within the obstacle's contact distance + 0.02 of its surface (a box shape holds at half the thickness, a field at the skin offset
                // + half the thickness; the lead's ruling on the band of a field)
                int Resting(float3[] x, float band)
                {
                    int n = 0;
                    var s = box; s.HalfExtents += band;
                    foreach (var p in x) if (InsideShape(s, p) && !InsideShape(box, p)) n++;
                    return n;
                }
                var sv = ClothValues.Scene(h.Rt.Model.Cloth);
                float boxContact = ClothValues.DefaultThickness * 0.5f, fieldContact = sv.SkinOffset + ClothValues.DefaultThickness * 0.5f;
                int n0 = Inside(free, 0f);
                Obstacle(h, cube, true, ClothObstacle.ShapeBox);
                var withBox = Settle();
                int n1 = Inside(withBox, 1e-3f), r1 = Resting(withBox, 0.02f);
                Obstacle(h, cube, true, ClothObstacle.ShapeMesh);
                var withMesh = Settle();
                string state = h.Part.ObstacleState(cube);
                int n2 = Inside(withMesh, 0.012f), r2 = Resting(withMesh, fieldContact + 0.02f);
                Info($"box {box.Center} half {box.HalfExtents}; without it {n0} particles inside; box: {n1} inside, {r1} resting on it; mesh ({state}): {n2} inside, {r2} resting");
                Check($"a box obstacle holds the hem: none inside, some resting within 0.02 of it (contact distance {F(boxContact, 3)}; present: {n0} inside without it)", n0 > 0 && n1 == 0 && r1 > 0, $"{n1} inside, {r1} resting");
                Check($"a mesh obstacle holds the hem: none inside past the field's error, some resting within its contact distance {F(fieldContact, 3)} + 0.02 of it", state == "mesh" && n2 == 0 && r2 > 0, $"{state}, {n2} inside, {r2} resting");
                // an edit of the scene's cloth values that leaves the obstacles and the voxel alone keeps the mesh field (read as Apply left it: no settle between)
                var w2 = h.Rt.Model.Cloth.Clone();
                int sub0 = w2.Substeps;
                w2.Substeps = SceneClothWorld.DefaultSubsteps + 2;
                var r2e = h.Session.Commands.Execute(new ClothWorldEditCommand(w2), ExecuteOptions.NotRecorded);
                h.Rt.ApplyNow();
                string kept = h.Part.ObstacleState(cube);
                Check("EC8: an edit of the scene's cloth values that leaves the obstacles and the voxel keeps the mesh obstacle's field (no bake again)", r2e.Ok && kept == "mesh", $"{(r2e.Ok ? "edited" : r2e.Code + ": " + r2e.Message)}; {kept}");
                var w3 = h.Rt.Model.Cloth.Clone();
                w3.Substeps = sub0;
                h.Session.Commands.Execute(new ClothWorldEditCommand(w3), ExecuteOptions.NotRecorded);
                h.Rt.ApplyNow();
                // the live set: a moved mesh obstacle's field carries its placement of the previous live solve (it wakes and carries the cloth like a
                // box); a move beyond jumpDistance carries none
                Edit(h, br, b => ClothEdits.SetMode(b.Find(top.Value), ClothPartEntry.ModeLive, out _));
                h.Frames(3);
                HS2Next.ClothKernel.ClothFieldDesc? LiveObstacleField()
                {
                    var c = h.Part.CharaState(br);
                    var col = c == null ? null : typeof(ClothChara).GetField("liveCol", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(c) as HS2Next.ClothKernel.ClothCollision;
                    if (col == null) return null;
                    for (int k = 0; k < col.Fields.Length; k++) if (col.Fields[k].Body == 0) return col.Fields[k];
                    return null;
                }
                var at0 = holder.position;
                h.Session.Set(cube, "transform.pos", new Vec3(centre.x + fwd.x * 0.02f, centre.y + fwd.y * 0.02f, centre.z + fwd.z * 0.02f));
                h.Rt.ApplyNow();
                h.Frames(1);
                var d1 = LiveObstacleField();
                h.Session.Set(cube, "transform.pos", new Vec3(centre.x + fwd.x * 1.02f, centre.y + fwd.y * 1.02f, centre.z + fwd.z * 1.02f));
                h.Rt.ApplyNow();
                h.Frames(1);
                var d2 = LiveObstacleField();
                float moved1 = d1 == null ? -1f : math.distance(d1.Value.FieldToWorld.c3.xyz, d1.Value.PrevFieldToWorld.c3.xyz);
                bool still2 = d2 != null && d2.Value.FieldToWorld.Equals(d2.Value.PrevFieldToWorld);
                Check("EC8: a moved mesh obstacle passes its previous placement in the live set (0.02 apart; present: equal before the fix); a move beyond jumpDistance passes none",
                      d1 != null && Math.Abs(moved1 - 0.02f) <= 1e-4f && still2,
                      d1 == null || d2 == null ? $"no live obstacle field (after the first move {(d1 != null)}, after the second {(d2 != null)}; the cube was at {at0})" : $"moved {G(moved1)} by 0.02; after the jump standing still {still2}");
                Edit(h, br, b => ClothEdits.SetMode(b.Find(top.Value), ClothPartEntry.ModeStill, out _));
                Obstacle(h, cube, false, null);
                // a mesh too large for a field: the cube at 24 x 8 x 24 units, far from the character (its box cannot touch the garment); at voxel 0.05 its
                // grid would have about 42 M nodes, over BodyField.MaxNodes
                var rb = h.Session.Set(cube, "transform.scale", new Vec3(24f / native.x, 8f / native.y, 24f / native.z));
                if (!rb.Ok) Check("the large cube's scale", false, rb.Code + ": " + rb.Message);
                h.Session.Set(cube, "transform.pos", new Vec3(centre.x + fwd.x * 60f, centre.y, centre.z + fwd.z * 60f));
                h.Rt.ApplyNow();
                var bigSize = ClothColliders.ItemBox(holder, out var bb, 0.7f, 0.6f) ? (Vector3)(bb.HalfExtents * 2f) : Vector3.zero;
                Obstacle(h, cube, true, ClothObstacle.ShapeMesh);
                Settle();
                string big = h.Part.ObstacleState(cube);
                bool limit = h.Rt.Findings.Any(f => f.Code == ClothFindings.Limit && f.NodeId == cube);
                Check("a mesh obstacle too large for a field (over BodyField.MaxNodes) acts as its box, with cloth.limit", big == "box" && limit, $"{big}, finding {limit} (the cube {bigSize})");
                Obstacle(h, cube, false, null);
                // the first base-game item of the first 200 rows whose meshes are all unreadable (as RagdollTest finds one)
                string nm = null, nmRef = null;
                int tried = 0;
                foreach (var row in services.Db.Items.Enumerate().OrderBy(x => x.Key.ToString().StartsWith("illusion.hs2#", StringComparison.Ordinal) ? 0 : 1))
                {
                    if (tried >= 200) break;
                    tried++;
                    string k = Key(h.Call(new { cmd = "item.add", @ref = row.Key.ToString() }));
                    var ir = k == null ? null : h.Rt.FindItem(k);
                    int readable = 0, unreadable = 0;
                    if (ir != null && ir.Holder)
                        foreach (var x in VisibilityApplier.OwnRenderers(ir.Holder))
                        {
                            if (!x.enabled || !x.gameObject.activeInHierarchy) continue;
                            Mesh m = x is SkinnedMeshRenderer sk ? sk.sharedMesh : x is MeshRenderer && x.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                            if (!m) continue;
                            if (m.isReadable) readable++; else unreadable++;
                        }
                    if (readable == 0 && unreadable > 0) { nm = k; nmRef = row.Key.ToString(); break; }
                    if (k != null) h.Call(new { cmd = "delete", key = k, undo = false });
                }
                if (nm == null) { Warn($"EC8 NOT READ: no item with only unreadable meshes among the first {tried} rows; the fallback to the box is not judged"); return; }
                Info($"the item without a readable mesh: {nmRef} (after {tried} rows)");
                h.Rt.ApplyNow();
                Obstacle(h, nm, true, ClothObstacle.ShapeMesh);
                Settle();
                string s2 = h.Part.ObstacleState(nm);
                bool finding = h.Rt.Findings.Any(f => f.Code == ClothFindings.MeshUnreadable);
                Check("an unreadable mesh asked as a mesh obstacle acts as its box, with cloth.meshUnreadable", s2 == "box" && finding, $"{s2}, finding {finding}");
            }
            finally { h.Dispose(); }
        });
    }
}
