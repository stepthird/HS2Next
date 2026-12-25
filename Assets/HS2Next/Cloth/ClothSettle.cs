// One instance's kernel objects together (graph, state, seams, grabs) and a settle over frames: whole steps until a frame's
// budget is spent; it ends at the criterion (the largest move over a step under 1e-4 units for 10 consecutive steps, or
// every free particle asleep) or at the cap (then settled is false). Its result depends on the start state and the step
// count only, so splitting it over frames changes no bit.
using System;
using System.Diagnostics;
using Unity.Collections;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>A graph with its state, seams and grabs (what one cloth instance or one part's chains solve).</summary>
    public sealed class ClothSim : IDisposable
    {
        public ClothGraph Graph;
        public ClothState State;
        public ClothSeams Seams;
        public ClothGrabs Grabs;

        /// <summary>Takes the graph (disposed with the sim) and makes an empty state, no seams and no grabs.</summary>
        public ClothSim(ClothGraph g)
        {
            Graph = g;
            State = new ClothState(g);
            Seams = ClothSeams.Empty(g.ParticleCount);
            Grabs = new ClothGrabs();
        }

        /// <summary>Replaces the seams (the old ones are disposed).</summary>
        public void SetSeams(ClothSeams s) { Seams?.Dispose(); Seams = s; }

        public ClothStepStats Step(ClothCollision c, in ClothParams prm, ClothLayout layout = ClothLayout.Auto, int steps = 1, float motionScale = 1f) =>
            ClothSolver.Step(Graph, State, Seams, Grabs, c, prm, layout, steps, motionScale);

        /// <summary>The anchors skinned from the graph's bind positions (or a drape's per particle; a moved anchor wakes the
        /// instance), a' (= a unless <see cref="ClothParams.AnchorOut"/>), and the relative contact's distances from the body
        /// field at the anchors. Call at a settle's start and, live, every frame.</summary>
        public void SetAnchors(NativeArray<float4x4> skinMatrices, ClothCollision c, in ClothParams prm, NativeArray<float3> bindPerParticle = default)
        {
            ClothSolver.SkinAnchors(Graph, bindPerParticle.IsCreated ? bindPerParticle : Graph.BindPosition, skinMatrices, State, prm);
            ClothSolver.AnchorsOut(State, c, prm);
            ClothSolver.ContactTargets(State, c, prm);
        }

        public long Bytes => Graph.Bytes + State.Bytes;

        public void Dispose()
        {
            Grabs?.Dispose(); Seams?.Dispose(); State?.Dispose(); Graph?.Dispose();
            Grabs = null; Seams = null; State = null; Graph = null;
        }
    }

    public sealed class ClothSettle
    {
        readonly ClothSim sim;
        readonly ClothCollision collision;
        readonly ClothParams prm;
        readonly ClothLayout layout;
        int calm;

        /// <summary>Steps taken.</summary>
        public int Steps { get; private set; }
        public int Cap { get; }
        public bool Ended { get; private set; }
        /// <summary>Ended at the criterion (not at the cap).</summary>
        public bool Settled { get; private set; }
        /// <summary>The largest particle move over the last step.</summary>
        public float MaxMove { get; private set; }
        /// <summary>The largest of the last 10 steps' moves.</summary>
        public float MaxMoveLast10 { get; private set; }
        /// <summary>Main-thread milliseconds spent in steps.</summary>
        public double Ms { get; private set; }
        /// <summary>Frames (calls of <see cref="Advance"/>) that ran at least one step.</summary>
        public int Frames { get; private set; }
        readonly float[] last10 = new float[10];

        /// <summary>A settle of <paramref name="sim"/> against <paramref name="collision"/> (kept for the whole run), capped
        /// at <paramref name="cap"/> steps (1-4,800).</summary>
        public ClothSettle(ClothSim sim, ClothCollision collision, in ClothParams prm, int cap = 1200, ClothLayout layout = ClothLayout.Auto)
        {
            this.sim = sim; this.collision = collision; this.prm = prm; this.layout = layout;
            Cap = math.clamp(cap, 1, 4800);
        }

        /// <summary>One step; true when the settle ended with it.</summary>
        public bool Step()
        {
            if (Ended) return true;
            var st = sim.Step(collision, prm, layout);
            Ms += st.Ms;
            Steps++;
            MaxMove = st.MaxMove;
            last10[(Steps - 1) % 10] = st.MaxMove;
            float m = 0f;
            for (int k = 0; k < math.min(10, Steps); k++) m = math.max(m, last10[k]);
            MaxMoveLast10 = m;
            calm = st.MaxMove < prm.SettleMove ? calm + 1 : 0;
            if (calm >= prm.SettleSteps || (st.Free > 0 && st.Awake == 0)) { Ended = true; Settled = true; }
            else if (Steps >= Cap) { Ended = true; Settled = false; }
            return Ended;
        }

        /// <summary>Whole steps until <paramref name="budgetMs"/> of main-thread time is spent (at least one step) or the
        /// settle ends; a budget of 0 or less runs to the end. True when it ended.</summary>
        public bool Advance(double budgetMs)
        {
            if (Ended) return true;
            var sw = Stopwatch.StartNew();
            Frames++;
            do { if (Step()) break; }
            while (budgetMs <= 0 || sw.Elapsed.TotalMilliseconds < budgetMs);
            return Ended;
        }
    }
}
