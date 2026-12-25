// ChainTest, more of R's groups: an unreadable garment is skipped (IG7), a node duplicate carries the entry and its paint into a working instance (IU8r),
// the ragdoll's snap resets a chain and a blended release does not (IJ3).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class ChainTest
{
    /// <summary>A motion stage that runs an action at its phase (tests only).</summary>
    sealed class ChainProbe : HS2Next.Motion.IMotionStage
    {
        readonly Action run;
        public ChainProbe(int phase, Action a) { Phase = (HS2Next.Motion.MotionPhase)phase; run = a; }
        public HS2Next.Motion.MotionPhase Phase { get; }
        public string Name => "test.chainprobe";
        public bool Enabled { get; set; } = true;
        public void Step(in HS2Next.Motion.MotionFrame frame) => run();
        public void Reset() { }
    }

    /// <summary>The largest |x - a| and |v| of an instance now.</summary>
    static (double x, double v) AtRest(ChainInstance ch)
    {
        double x = 0, v = 0;
        for (int i = 0; i < ch.State.Count; i++) { x = Math.Max(x, math.distance(ch.State.X[i], ch.State.A[i])); v = Math.Max(v, math.length(ch.State.V[i])); }
        return (x, v);
    }

    static void Headless_M_More()
    {
        Group("IG7", "a garment whose mesh cannot be read is skipped (hair.surfaceSkipped names it); readable it is a surface", () =>
        {
            var h = NewHost();
            Mesh copy = null;
            SkinnedMeshRenderer smr = null;
            Mesh orig = null;
            try
            {
                var br = BrChan(h);
                Idle(h, br);
                string hair = ClothPartKeys.Canonical("hair:back");
                HairUse(h, br, hair);
                h.Frames(3);
                var cc = Chara(h, br);
                var slot = cc?.Surfaces?.Slots().FirstOrDefault(s => ClothPartKeys.Same(s.part, "clothes:top"));
                smr = slot?.smr;
                if (smr == null) { Check("BR-Chan's top as a surface", false); return; }
                orig = smr.sharedMesh;
                copy = UnityEngine.Object.Instantiate(orig);
                copy.UploadMeshData(true);   // no longer readable
                smr.sharedMesh = copy;
                h.Frames(2);
                bool skipped = cc.Surfaces.Skipped.Contains(smr.name) && !cc.Surfaces.Slots().Any(s => s.smr == smr);
                smr.sharedMesh = orig;
                h.Frames(2);
                bool back = cc.Surfaces.Slots().Any(s => s.smr == smr) && !cc.Surfaces.Skipped.Contains(smr.name);
                Check($"{smr.name}: unreadable, skipped and named ({skipped}; present: readable copy flag {copy.isReadable}); readable again, a surface ({back})", skipped && !copy.isReadable && back, "");
            }
            finally
            {
                if (smr && orig) smr.sharedMesh = orig;
                if (copy) UnityEngine.Object.DestroyImmediate(copy);
                h.Dispose();
            }
        });

        Group("IU8r", "a node duplicate copies the chain entry (values, paint by root name) and builds its instance", () =>
        {
            var h = NewHost();
            try
            {
                var br = BrChan(h);
                Idle(h, br);
                string hair = ClothPartKeys.Canonical("hair:back");
                HairUse(h, br, hair);
                h.Frames(2);
                var ch = Inst(h, br, hair);
                string root = ch.Chains[0].RootName;
                PaintChain(h, br, hair, root, ch.Chains[0].ParticleCount, ClothPaintedChain.ShapeName, 150);
                var r = h.Rt.Ops.Duplicate(new[] { br });
                string dup = r.Ok ? r.NewId : null;
                h.Rt.ApplyNow();
                h.Frames(3);
                var d = dup != null ? Inst(h, dup, hair) : null;
                bool painted = d?.Entry?.PaintOf(root)?.Shape?.All(v => v == 150) == true;
                int first = d == null ? -1 : Enumerable.Range(0, d.Particles).FirstOrDefault(i => d.ChainOf(i) == 0 && !d.IsRoot(i));
                bool applied = d != null && first > 0 && Math.Abs(d.State.Params[first].Shape - 1.5f * d.Values.Shape) < 1e-6f;
                Check($"the duplicate has the instance ({d?.Particles ?? 0} particles), the paint of {root} by name and in effect (shape {(d != null && first > 0 ? G(d.State.Params[first].Shape) : "-")})",
                      d != null && painted && applied, dup ?? (r.Code + ": " + r.Message));
            }
            finally { h.Dispose(); }
        });

        Group("IG2", "a draped top (7.2) is met at its drape: the surface the hair meets is the drape's (moved > 0.05 near the hair from the undraped top)", () =>
        {
            var h = NewHost();
            try
            {
                var br = BrChan(h);
                Idle(h, br);
                string hair = ClothPartKeys.Canonical("hair:back"), top = ClothPartKeys.Canonical("clothes:top");
                HairUse(h, br, hair);
                h.Frames(3);
                var cc = Chara(h, br);
                var ch = Inst(h, br, hair);
                var slot = cc?.Surfaces?.Slots().FirstOrDefault(s => ClothPartKeys.Same(s.part, top));
                if (slot?.smr == null) { Check("the top as a surface", false); return; }
                var smr = slot.Value.smr;
                int nv = smr.sharedMesh.vertexCount;
                var before = new float3[nv];
                for (int i = 0; i < nv; i++) before[i] = cc.Surfaces.Surface.Position(slot.Value.slot, i);
                // the top as a still drape, settled
                var w = h.Part.Worn(br).First(p => ClothPartKeys.Same(p.Part, top)).Renderers.First(x => x.Renderer == smr.name);
                EditBlock(h, br, b => ClothEdits.Use(b, w.Key, ClothPartEntry.ModeStill, null, out string why) == null ? why : null);
                var run = h.Part.Settle(br, new[] { w.Key }, 200, ExecuteOptions.NotRecorded);
                int f = 0;
                while (!run.Done && f++ < 20000) h.Frames(1);
                h.Frames(3);
                var after = cc.Surfaces.Slots().FirstOrDefault(s => s.smr == smr);
                double moved = 0, near = 0;
                if (after.smr != null && smr.sharedMesh.vertexCount == nv)
                    for (int i = 0; i < nv; i++)
                    {
                        float3 p = cc.Surfaces.Surface.Position(after.slot, i);
                        double d = math.distance(before[i], p);
                        moved = Math.Max(moved, d);
                        bool close = false;
                        for (int k = 0; k < ch.Particles && !close; k++) close = math.distance(ch.State.X[k], p) < 0.5f;
                        if (close) near = Math.Max(near, d);
                    }
                bool met = after.smr != null && (cc.Surfaces.MaskFor(ch, ch.BoneSet) & (1UL << after.slot)) != 0;
                bool isCopy = cc.Surfaces.MeshOf(smr) == smr.sharedMesh;
                Check($"the draped top is the surface the hair meets ({met}) from the drape's mesh ({isCopy}); its vertices moved {F(moved)} > 0.05 from the undraped top (near the hair {F(near)}; settled {run.Done})",
                      met && isCopy && moved > 0.05 && run.Done, "");
            }
            finally { h.Dispose(); }
        });

        Group("IJ2", "a Timeline restart (PhysicsJumps.ArmNextStep) resets the chains at the next step: their particles start from the animated pose", () =>
        {
            var h = NewHost();
            try
            {
                var br = BrChan(h);
                Idle(h, br);
                string hair = ClothPartKeys.Canonical("hair:back");
                HairUse(h, br, hair);
                h.Frames(30);
                var ch = Inst(h, br, hair);
                Place(h, br, Vector3.zero, new Vector3(0f, 60f, 0f));
                h.Frames(3);
                double before = Swing(ch);
                var r = h.Rt.FindChara(br);
                (double x, double v) seen = (double.NaN, double.NaN);
                var probe = new ChainProbe(745, () => seen = AtRest(ch));
                r.Motion.Add(probe);
                try
                {
                    bool armed = PhysicsJumps.ArmNextStep(r, PhysicsJumps.Timeline);
                    h.Frames(1);
                    Check($"armed ({armed}): at 745 of the jump's frame every particle at its animated place (|x - a| {G(seen.x)}) with v = 0 ({G(seen.v)}) (present: it swung {F(before)} > 0.05)",
                          armed && seen.x <= 1e-6 && seen.v == 0 && before > 0.05, "");
                }
                finally { r.Motion.Remove(probe); }
                Place(h, br, Vector3.zero, Vector3.zero);
                h.Frames(10);
            }
            finally { h.Dispose(); }
        });

        Group("IJ3", "the ragdoll's snap and an immediate release reset a chain to its animated pose (at 745 of their frame)", () =>
        {
            // a headless ragdoll world lives in a preview scene, as RagdollTest.Run sets it
            var makeScene = RagdollWorld.MakeScene;
            var freeScene = RagdollWorld.FreeScene;
            RagdollWorld.MakeScene = () => UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            RagdollWorld.FreeScene = sc => UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(sc);
            var h = NewHost();
            try
            {
                var br = BrChan(h);
                Idle(h, br);
                string hair = ClothPartKeys.Canonical("hair:back");
                HairUse(h, br, hair);
                h.Frames(30);
                var ch = Inst(h, br, hair);
                Place(h, br, Vector3.zero, new Vector3(0f, 45f, 0f));
                h.Frames(3);
                double swung = Swing(ch);
                var r = h.Rt.FindChara(br);
                (double x, double v) seen = (double.NaN, double.NaN);
                // every 745 sample with the instance's jump resets so far (AppCore.Call pumps the command's own frame before it returns)
                var samples = new List<(double x, double v, int resets)>();
                var probe = new ChainProbe(745, () =>
                {
                    var now = Inst(h, br, hair) ?? ch;   // the instance now (a command may rebuild it)
                    seen = AtRest(now);
                    samples.Add((seen.x, seen.v, now.JumpResets));
                });
                r.Motion.Add(probe);
                // the lead's rulings of 16:5x and 19:1x: the chain read right after the reset at the point that performs it - inside the command (read
                // when it returns), or in a frame's write at 410 (read at that frame's 745, the first readable point after it; no chain step between);
                // the jump count and the 745 values of the 5 frames after the command printed beside
                // the chain right after its reset (the lead's 19:1x): the 745 sample of the frame in which the instance's jump resets rose (the ragdoll's
                // reset runs in the command's own frame, which AppCore.Call pumps, before 745; no chain step between); the samples after it printed
                (double x, double v, int frame, string trace) JumpAfter(Action command)
                {
                    int resets0 = (Inst(h, br, hair) ?? ch).JumpResets;
                    samples.Clear();
                    command();
                    for (int f = 0; f < 4; f++) h.Frames(1);
                    int k = samples.FindIndex(sm => sm.resets > resets0);
                    var trace = string.Join("; ", samples.Select((sm, i) => $"sample {i}: resets {sm.resets}, |x - a| {G(sm.x)}, |v| {G(sm.v)}"));
                    return k < 0 ? (double.NaN, double.NaN, -1, trace) : (samples[k].x, samples[k].v, k, trace);
                }
                try
                {
                    h.Ok(new { cmd = "ragdoll.build", key = br, undo = false }, "ragdoll.build");
                    h.Frames(30);
                    // the snap: every part to its target (ragdoll.set snap), the chains reset after the next write
                    var snap = JumpAfter(() => h.Ok(new { cmd = "ragdoll.set", key = br, snap = true }, "ragdoll.set snap"));
                    // the body moves under the ragdoll for 30 frames (the hair swings), then the immediate release (blend false)
                    h.Frames(30);
                    double before = Swing(ch);
                    var rel = JumpAfter(() => h.Ok(new { cmd = "ragdoll.release", key = br, undo = false }, "an immediate release"));
                    Info($"the snap's reset read at 745 sample {snap.frame}: {snap.trace}");
                    Info($"the release's reset read at 745 sample {rel.frame}: {rel.trace}");
                    Check($"the snap: right after its reset |x - a| {G(snap.x)}, |v| {G(snap.v)}; the immediate release: {G(rel.x)}, {G(rel.v)} (present: it swung {F(swung)} and {F(before)} > 0.01)",
                          snap.x <= 1e-6 && snap.v == 0 && rel.x <= 1e-6 && rel.v == 0 && swung > 0.01 && before > 0.01, "");
                    Info("the blended release (RB14B: resets nothing) needs a running scene clock with a blend time: not exercised in this headless row");
                }
                finally { r.Motion.Remove(probe); }
                Place(h, br, Vector3.zero, Vector3.zero);
                h.Frames(5);
            }
            finally { h.Dispose(); RagdollWorld.MakeScene = makeScene; RagdollWorld.FreeScene = freeScene; }
        });
    }
}
