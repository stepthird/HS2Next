// ChainStageTimes: the split of stage 810 (cloth.step) by part (the lead's ruling of 2026-11-18 05:1x, K12), for the player's timing rows.
// Off (the default) each part costs one static bool test and the jobs are scheduled exactly as without it; on, two Stopwatch reads a part,
// and the garments' frame is completed before the chains' group job is scheduled, so the two job walls read apart. Parts, in StepChains'
// order (ms summed over the frames since the last reset; all characters):
//   gather        the instances' re-take, switches, animated pose (ReadPose) and values (main thread)
//   settings      the settings and the roots' carry measures (main thread)
//   body          the skinned body's fields: blend weights, the bake poll, the skin matrices, SetSkin (main thread)
//   garments      the garments' frame on the main thread: the slots' sync, bounds, reach spheres, skin matrices, the schedule
//   collide       the collision sets, the garment masks and the frame data (main thread)
//   waitGarments  the wait for the garments' frame (its job wall; counted only while on)
//   waitChains    the chains' group job: its schedule and the wait (its job wall)
//   port          the carry bookkeeping and the bone port's writes (main thread)
//   orient        the garments' orientation when due
//   stage         the whole of stage 810 (cloth.step) on the frames it ran, so the rest (the live cloth instances, the seek test, the
//                 held frames) is stage minus the parts
using System.Diagnostics;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>One reading of <see cref="ChainStageTimes"/>: ms per frame by part (chain frames: the frames that stepped at least one chain
    /// instance; stage frames: every cloth.step of a character while on).</summary>
    public struct ChainStageSplit
    {
        public int ChainFrames, StageFrames;
        public double Gather, Settings, Body, Garments, Collide, WaitGarments, WaitChains, Port, Orient;
        /// <summary>The body part's own split (K13): the bake poll and the blend weights, the skin matrices' gather, SetSkin.</summary>
        public double BodyBlend, BodyGather, BodySetSkin;
        /// <summary>The garments' own split (K14): on the main thread the slots' sync, the reach spheres, the slots' bounds and skin matrices, the
        /// surface's schedule; the job wall by stage (when on, the surface runs stage by stage, completed in the garments part, so WaitGarments
        /// reads ~0): occupancy, skinning, triangles, compaction + hash.</summary>
        public double GarmentsSync, GarmentsSpheres, GarmentsSlots, GarmentsSchedule, GarmentsOcc, GarmentsSkin, GarmentsTris, GarmentsHash;
        /// <summary>Stage 810 a frame (per stage frame).</summary>
        public double Stage;
        /// <summary>The parts summed (per chain frame).</summary>
        public double Parts => Gather + Settings + Body + Garments + Collide + WaitGarments + WaitChains + Port + Orient;

        public override string ToString() =>
            $"chain frames {ChainFrames}, stage frames {StageFrames}: gather {Gather:0.0000}, settings {Settings:0.0000}, body {Body:0.0000}, garments {Garments:0.0000}, " +
            $"collide {Collide:0.0000}, wait garments {WaitGarments:0.0000}, wait chains {WaitChains:0.0000}, port {Port:0.0000}, orient {Orient:0.0000}; parts {Parts:0.0000}; stage {Stage:0.0000} ms " +
            $"(body: blend {BodyBlend:0.0000}, gather {BodyGather:0.0000}, setSkin {BodySetSkin:0.0000}; garments: sync {GarmentsSync:0.0000}, spheres {GarmentsSpheres:0.0000}, " +
            $"slots {GarmentsSlots:0.0000}, schedule {GarmentsSchedule:0.0000}, occupancy {GarmentsOcc:0.0000}, skinning {GarmentsSkin:0.0000}, triangles {GarmentsTris:0.0000}, hash {GarmentsHash:0.0000})";
    }

    public static class ChainStageTimes
    {
        internal const int Gather = 0, Settings = 1, Body = 2, Garments = 3, Collide = 4, WaitGarments = 5, WaitChains = 6, Port = 7, Orient = 8, Stage = 9,
            BodyBlend = 10, BodyGather = 11, BodySetSkin = 12,
            GarmentsSync = 13, GarmentsSpheres = 14, GarmentsSlots = 15, GarmentsSchedule = 16, GarmentsOcc = 17, GarmentsSkin = 18, GarmentsTris = 19, GarmentsHash = 20, Count = 21;

        /// <summary>The split is taken while true (tests and the player's probe; the product leaves it false).</summary>
        public static bool On;
        /// <summary>K14: with <see cref="On"/>, only the stage's whole is timed - the parts are not, and the jobs run as in the product (the
        /// garments' frame overlapping the main thread's work), so a reordering's gain reads in Stage.</summary>
        public static bool StageOnly;
        internal static bool Parts => On && !StageOnly;

        static readonly long[] ticks = new long[Count];
        static int chainFrames, stageFrames;

        internal static long Now => Stopwatch.GetTimestamp();
        internal static void Add(int part, long since) => ticks[part] += Stopwatch.GetTimestamp() - since;
        internal static void AddTicks(int part, long t) => ticks[part] += t;
        internal static void AddMs(int part, double ms) => ticks[part] += (long)(ms * Stopwatch.Frequency / 1000.0);
        internal static void ChainFrame() => chainFrames++;
        internal static void StageFrame(long since) { ticks[Stage] += Stopwatch.GetTimestamp() - since; stageFrames++; }

        /// <summary>The split since the last reset; <paramref name="reset"/> starts a new count.</summary>
        public static ChainStageSplit Read(bool reset = false)
        {
            double f = Stopwatch.Frequency;
            double C(int i) => chainFrames == 0 ? 0 : ticks[i] * 1000.0 / f / chainFrames;
            var s = new ChainStageSplit
            {
                ChainFrames = chainFrames, StageFrames = stageFrames,
                Gather = C(Gather), Settings = C(Settings), Body = C(Body), Garments = C(Garments), Collide = C(Collide),
                WaitGarments = C(WaitGarments), WaitChains = C(WaitChains), Port = C(Port), Orient = C(Orient),
                BodyBlend = C(BodyBlend), BodyGather = C(BodyGather), BodySetSkin = C(BodySetSkin),
                GarmentsSync = C(GarmentsSync), GarmentsSpheres = C(GarmentsSpheres), GarmentsSlots = C(GarmentsSlots), GarmentsSchedule = C(GarmentsSchedule),
                GarmentsOcc = C(GarmentsOcc), GarmentsSkin = C(GarmentsSkin), GarmentsTris = C(GarmentsTris), GarmentsHash = C(GarmentsHash),
                Stage = stageFrames == 0 ? 0 : ticks[Stage] * 1000.0 / f / stageFrames,
            };
            if (reset) Reset();
            return s;
        }

        public static void Reset()
        {
            for (int i = 0; i < Count; i++) ticks[i] = 0;
            chainFrames = stageFrames = 0;
        }
    }
}
