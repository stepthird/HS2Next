// ClothTest.render: the wet film on a draped garment (ER8): a stain on BR-Chan's draped top resolves its film to the cloth's mesh copy (the film draws the
// renderer's mesh with its bones, so the drape is wet where it hangs). A stain needs a graphics device, so this group runs in the render row.
using System;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class ClothTest
{
    static void RenderWet()
    {
        if (!Want("ER8")) return;
        Group("ER8", "the wet film on a draped garment resolves to the copy", () =>
        {
            var h = NewHost();
            ClothPart.SettleFrameMs = 200;
            try
            {
                string br = BrChan(h);
                Idle(h, br);
                var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
                if (top == null) return;
                SettleNow(h, br, new[] { top.Value }, 20, ExecuteOptions.NotRecorded);
                h.Rt.ApplyNow();
                var inst = Inst(h, br, top.Value);
                h.Ok(new { cmd = "wet.stain", key = br, name = "cloth", target = new { key = br, bone = "cf_J_Spine02", offset = new[] { 0f, 0f, 0f } }, radius = 2f, spread = 0.2f, tail = 0.2f }, "a stain on her chest");
                h.Frames(60);
                var rig = h.Rt.GetPart<WetPart>()?.RigOf(br);
                var slot = rig?.Slots.Values.FirstOrDefault(s => s.Target?.Renderer == inst.Smr);
                Info("wet slots: " + (rig == null ? "no rig" : string.Join(", ", rig.Slots.Values.Select(s => (s.Target?.Renderer ? s.Target.Renderer.name : "?") + (s.Film != null ? " film" : " no film")))) + "; no-film targets " + (rig?.NoFilm ?? 0));
                if (slot == null) { Check("a stain on the draped top (present)", false, "no wet slot on " + inst.Smr.name); return; }
                var film = slot.Film?.Renderer;
                Check("the film of the draped top draws the cloth's copy with the garment's bones (present: a stain on the garment)",
                      film && ReferenceEquals(film.sharedMesh, inst.Copy) && film.bones.SequenceEqual(inst.Smr.bones),
                      film ? $"film mesh = copy {ReferenceEquals(film.sharedMesh, inst.Copy)}, owned {ClothMeshes.IsOwned(film.sharedMesh)}" : "no film (" + (rig?.NoFilm ?? 0) + " targets without one)");
            }
            finally { h.Dispose(); }
        });
    }
}
