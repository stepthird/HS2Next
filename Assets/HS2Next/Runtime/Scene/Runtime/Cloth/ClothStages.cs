// The foundation's two motion stages of a character that has a cloth or chain instance (a character without one has neither):
//   cloth.restore  -97   every bone the bone port wrote back to its rest local rotation, before the pose sources run
//   cloth.step     810   after the dynamic bones (800), before Final (900): the live instances and the chains, in substeps of the frame's time
//                        (the scene clock's FrameDt times the character's time scale): accum += dt, one substep per 1/(60 n) s, at most maxSubsteps in a
//                        running frame (the rest dropped and counted), none dropped inside scene.step or while a capture rate is set; a frame of no
//                        time writes nothing new (bones held, the mesh copy unchanged)
// The step stage is a physics stage for CharaMotion's paused settle (IPhysicsStage): its Reset is the jump reset of its live instances, and a settle's
// frames run substeps as above. Still instances are never touched by it.
using HS2Next.Motion;

namespace HS2Next.Scenes.Runtime
{
    public sealed class ClothRestoreStage : IMotionStage
    {
        readonly ClothChara chara;
        public ClothRestoreStage(ClothChara c) { chara = c; }
        public const string StageName = "cloth.restore";
        public MotionPhase Phase => (MotionPhase)(-97);
        public string Name => StageName;
        public bool Enabled { get; set; } = true;
        public void Step(in MotionFrame frame) => chara.RestoreBones();
        public void Reset() { }
    }

    public sealed class ClothStepStage : IMotionStage, IPhysicsStage, IJumpTarget
    {
        readonly ClothChara chara;
        public ClothStepStage(ClothChara c) { chara = c; }
        public const string StageName = "cloth.step";
        public MotionPhase Phase => (MotionPhase)810;
        public string Name => StageName;
        public bool Enabled { get; set; } = true;
        public void Step(in MotionFrame frame)
        {
            if (!ChainStageTimes.On) { chara.StepLive(frame.Dt); return; }
            long t = ChainStageTimes.Now;   // K12: the stage's whole for the split
            chara.StepLive(frame.Dt);
            ChainStageTimes.StageFrame(t);
        }

        /// <summary>A history drop (CharaMotion.ResetAll, the paused settle): the jump reset of the live instances.</summary>
        public void Reset() => chara.JumpReset();
        public void JumpRestore() => chara.RestoreBones();
        public void JumpReset() => chara.JumpReset();
        public bool HasJumpTargets => chara.HasLive;
    }
}
