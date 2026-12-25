// ClothTest: the vertex port and the mesh copies (ER1-ER3) and a settle's history entry (EU2), on BR-Chan's own top in Idle_00.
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
    static SkinnedMeshRenderer RendererOf(Host h, string k, ClothGarmentKey key) =>
        h.Rt.FindChara(k).Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == key.Renderer && s.sharedMesh && s.sharedMesh.vertexCount == key.Vertices);

    static List<string> Attributes(Mesh m)
    {
        var l = new List<string> { "vertices " + m.vertexCount, "submeshes " + m.subMeshCount };
        foreach (var a in m.GetVertexAttributes()) l.Add(a.attribute + " " + a.format + "x" + a.dimension);
        l.Add("bindposes " + m.bindposes.Length);
        l.Add("blend shapes " + m.blendShapeCount);
        return l;
    }

    static bool SameAttributes(Mesh a, Mesh b, out string why)
    {
        why = null;
        if (a.vertexCount != b.vertexCount) { why = "vertex count"; return false; }
        if (a.subMeshCount != b.subMeshCount) { why = "submeshes"; return false; }
        if (!Attributes(a).SequenceEqual(Attributes(b))) { why = "attribute layout"; return false; }
        for (int s = 0; s < a.subMeshCount; s++) if (!a.GetIndices(s).SequenceEqual(b.GetIndices(s))) { why = "indices of submesh " + s; return false; }
        if (!a.vertices.SequenceEqual(b.vertices)) { why = "positions"; return false; }
        if (!a.normals.SequenceEqual(b.normals)) { why = "normals"; return false; }
        if (!a.tangents.SequenceEqual(b.tangents)) { why = "tangents"; return false; }
        if (!a.colors32.SequenceEqual(b.colors32)) { why = "colours"; return false; }
        var ua = new List<Vector4>(); var ub = new List<Vector4>();
        for (int c = 0; c < 8; c++)
        {
            a.GetUVs(c, ua); b.GetUVs(c, ub);
            if (!ua.SequenceEqual(ub)) { why = "uv" + c; return false; }
        }
        if (!a.boneWeights.SequenceEqual(b.boneWeights)) { why = "weights"; return false; }
        if (!a.bindposes.SequenceEqual(b.bindposes)) { why = "bind poses"; return false; }
        return true;
    }

    static void Headless_A_Ports()
    {
        if (!(Want("ER1") || Want("ER2") || Want("ER3") || Want("EU2"))) return;
        var h = NewHost();
        ClothPart.SettleFrameMs = 200;
        try
        {
            string br = BrChan(h);
            Idle(h, br);
            var w = Worn(h, br, "clothes:top", TopRenderer);
            if (w == null) { current = "ER1"; Check("BR-Chan's top is worn", false); return; }
            var smr = RendererOf(h, br, w.Key);
            var source = smr.sharedMesh;
            ulong srcHash = MeshHash(source);
            var srcBounds = smr.localBounds;
            long writes0 = ClothMeshes.Writes, refused0 = ClothMeshes.Refused;
            Info($"BR-Chan's top {w.Key}: source mesh {source.name}, readable {source.isReadable}; {Load()}");
            var key = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer, record: true);
            if (key == null) return;
            var inst = Inst(h, br, key.Value);
            var copy = smr.sharedMesh;

            Group("ER2", "the copy has the source's attributes bit for bit before the first write", () =>
            {
                Info("the source's attributes: " + string.Join(", ", Attributes(source)));
                Check("an instance was built and the renderer draws a copy", inst != null && copy != source && ClothMeshes.IsOwned(copy), $"instance {(inst != null)}, copy {(copy != source)}, owned {ClothMeshes.IsOwned(copy)}");
                Check("the copy's attributes equal the source's", SameAttributes(source, copy, out string why), why ?? "positions, normals, tangents, colours, uv0-7, weights, bind poses, indices equal");
            });

            var sumBefore = h.Session.Commands.UndoList.Count;
            ClothRun run = null;
            Group("EU2", "a settle is one entry at its end; a cancelled settle none; undo restores the drape before it", () =>
            {
                run = SettleNow(h, br, new[] { key.Value }, 60, ExecuteOptions.From(CommandSource.User));
                Info("settle: " + Res(run));
                var top = h.Session.Commands.UndoList.FirstOrDefault();   // newest first
                int entries = h.Session.Commands.UndoList.Count - sumBefore;
                h.Rt.ApplyNow();
                var e = BlockOf(h, br).Find(key.Value);
                int moved = 0;
                var cv = smr.sharedMesh.vertices; var sv = source.vertices;
                for (int i = 0; i < cv.Length; i++) if (Vector3.Distance(cv[i], sv[i]) > 1e-3f) moved++;
                Check("the settle ended", run.Done && run.ErrorCode == null, Res(run));
                Check("the settle's end is one entry «Drape» (present: the drape moved " + moved + " vertices > 0.001)", entries == 1 && top?.Label == ClothEditCommand.LabelDrape && e?.Drape != null && moved > 0,
                      $"entries {entries}, label {top?.Label}, drape {e?.Drape ?? "null"}");
                ulong draped = MeshHash(smr.sharedMesh);
                // a cancelled settle: no entry, the shape back
                int n0 = h.Session.Commands.UndoList.Count;
                var run2 = h.Part.Settle(br, new[] { key.Value }, 400, ExecuteOptions.From(CommandSource.User));
                h.Frames(2);
                bool wasSettling = h.Part.IsSettling(br);
                int cancelled = h.Part.CancelSettle(br, null);
                h.Frames(1);
                Check("a cancelled settle makes no entry and puts the drape back", wasSettling && cancelled == 1 && run2.Done && h.Session.Commands.UndoList.Count == n0 && MeshHash(smr.sharedMesh) == draped,
                      $"settling {wasSettling}, cancelled {cancelled}, done {run2.Done} ({run2.ErrorCode}), entries {h.Session.Commands.UndoList.Count - n0}, shape back {MeshHash(smr.sharedMesh) == draped}");
                // undo: the drape before the settle (none: the source's shape)
                var u = h.Session.Commands.Undo();
                h.Rt.ApplyNow();
                var e2 = BlockOf(h, br).Find(key.Value);
                Check("undo of the settle restores the drape before it (none: the source's positions)", u.Ok && e2 != null && e2.Drape == null && MeshHash(smr.sharedMesh) == srcHash,
                      $"undo {u.Ok}, drape {e2?.Drape ?? "null"}, mesh = source {MeshHash(smr.sharedMesh) == srcHash}");
                var r = h.Session.Commands.Redo();
                h.Rt.ApplyNow();
                Check("redo brings the drape back bit for bit", r.Ok && MeshHash(smr.sharedMesh) == draped, $"redo {r.Ok}");
            });

            Group("ER3", "bounds: the drape lifted 1 unit stays inside localBounds; opt-out restores the source's", () =>
            {
                inst = Inst(h, br, key.Value);
                var x = inst.Sim.State.X;
                for (int i = 0; i < x.Length; i++) x[i] += new float3(0f, 1f, 0f);
                inst.WritePort(inst.Skin);
                var b = smr.localBounds;
                var space = smr.rootBone ? smr.rootBone : smr.transform;
                int outside = 0;
                var pts = Skinned(smr);
                foreach (var p in pts)
                {
                    var l = space.InverseTransformPoint(p);
                    var bb = b; bb.Expand(1e-3f);
                    if (!bb.Contains(l)) outside++;
                }
                Check("every vertex of the lifted drape lies inside the renderer's bounds", outside == 0, $"{outside} of {pts.Length} outside; bounds {b}, the source's {srcBounds}");
                inst.StillHere();
                inst.WriteRest();
            });

            Group("ER1", "no shared mesh is written; a forced write to the bundle mesh is refused; opt-out draws the source mesh again", () =>
            {
                long writes = ClothMeshes.Writes - writes0, refused = ClothMeshes.Refused - refused0;
                Check("every write went into an owned copy (present: writes " + writes + " > 0)", writes > 0 && refused == 0, $"writes {writes}, refused {refused}");
                var pos = new List<Vector3>(source.vertices);
                bool wrote = ClothMeshes.Write(source, pos, null, null);
                Check("a forced write to the bundle mesh is refused and counted", !wrote && ClothMeshes.Refused - refused0 == 1, $"written {wrote}, refused {ClothMeshes.Refused - refused0}");
                Check("the bundle mesh is unchanged", MeshHash(source) == srcHash);
                var c = smr.sharedMesh;
                Unuse(h, br, "clothes:top");
                Check("after opt-out the renderer draws the source mesh object again, its bounds back, the copy gone",
                      ReferenceEquals(smr.sharedMesh, source) && smr.localBounds == srcBounds && !ClothMeshes.IsOwned(c) && !c,
                      $"source {ReferenceEquals(smr.sharedMesh, source)}, bounds {smr.localBounds == srcBounds}, copy destroyed {!c}");
            });
        }
        finally { h.Dispose(); }
    }
}
