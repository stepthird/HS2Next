// The values of the cloth foundation by name, Unity-free: their defaults, limits and scopes. A part's values and a chain's live in the `values` objects
// of the scene's cloth block (ClothValueSet: every member as read) and in a garment definition's section 4; the scene's values are the members of the scene's block (SceneClothWorld).
// A value is written only when it differs from its default: setting a value back to its default (or to JSON null) takes it out. A command beyond a limit is refused with a text that
// names `cloth.limit`; a value a file brought outside its limits, or of another type, is kept, reported (`cloth.range`) and acts clamped (or as its default) when applied.
//   part   maxDistance 0.5 (0-5), stretchLimit 0.1 (0-1), seamWeld / innerFaces / islandAttach true, stretchCompliance 0, bendCompliance 1e-3, grabCompliance 1e-7,
//          seamCompliance 0 (0-1 each), damping 2 (0-20), friction [0.7, 0.6] (0-2 each, kinetic not above static), thickness 0.01 (0.002-0.05), selfCollision off (auto, on, off),
//          layer by kind (0-3), layerGap 0.01 (0-0.05), gravityScale 1 (0-2), settleSteps 1200 (1-4800); and for the drape tools doubleSided false, avoidOthers false,
//          shrink 0 (0-0.3), shrinkMovedOnly true, shrinkMoved 0.02 (0.005-0.5), compression 0.9 (0-1), weightReach 0.3 (0.01-2); and for tearing (7.3) tearable false,
//          tearLimit 3 (1.05-40: the stretch ratio at which an edge of a tearable garment breaks; the lead's ruling 08:01), tearOpen 0.1 (0-0.5: the gap between a tear's two sides; the lead's ruling 05:4x);
//          and (7.3a) tearRuns false (a stretch tear runs from its tip when on; off by the lead's ruling after QE3), damage 0.5 (0-1: a «Quick tear» click's amount)
//   look   (7.3a, a look entry's values, `looks[i].values`, the defaults are the preset «Bold») look true, frayWidth 0.1 (0-0.3), threads 0.55
//          (0-1), threadPitch 0.02 (0.002-0.05), threadLength 0.7 (0-1), ragged 0.10 (0-0.15; «Bold»'s 10 mm: the lead's ruling from G's bench, QF7), raggedSize 0.25 (0.01-1), edgeTint 0.25 (-1-1), edgeBand 0 (0-0.05; 0 in both presets since the owner's trial fix F3: no dark outline by default),
//          frayHems false, seed by renderer (1-16,777,215: FNV-1a of "<part>/<renderer>", LookSeedOf)
//   chain  (7.4; a chain entry's values) shape 1 (0-4), angle 1 (0-2), damping 1 (0-4), inertia 1 (0-2), gravity 1 (0-3), sag 0 (0-1),
//          radius 1 (0-4), lateral 0.5 (0-1), lateralBand 0.25 (0-0.5), lateralReach 2 (1-4), windResponse 15 (0-100), maxSpeed 0 (0-200), collideBody / collideClothes
//          true. 7.1's chainBend, chainReach and chainRadius left the table (15.4): a file's are unknown members, kept and not applied.
//   scene  voxel 0.05 (0.035 or 0.05), skinOffset 0.025 (0.015-0.05 and at least twice the voxel's error: 0.0101 at 0.05, 0.0065 at 0.035), substeps 8 (4-16),
//          maxSubsteps 4 x substeps (substeps to 4 x substeps; absent while it is 4 x substeps), floor map (map, feet, none), others true, jumpDistance 0.5 (0.05-5),
//          resettleAuto false
//   wind   (7.4, 9; the scene block's `wind`, SceneClothWind) speed 0 (0-200; 0 = off), yaw 90 (-360-360; 0 toward +z, 90 a side wind across a character facing +z), pitch 0 (-90-90), gust 0.3 (0-1), gustPeriod 4 (0.5-20),
//          turbulence 0.3 (0-1), scale 5 (1-50), seed 1 (0-65535), map false
// Two scopes may use one name (a part's and a chain's damping, a look's and the wind's seed): a row is found by its scope and name (Row(name, scope)); Row(name) and the
// other lookups by name alone give the first row of that name in the table (the part's, the look's), as before 7.4.
// A layer's default by kind: innerTop, innerBottom, pantyhose, socks 0; top, bottom, gloves, shoes 1; accessories and hair 2. A part's value acts from its entry, else from its
// garment definition's values (section 4), else (the layer) from the definition's section 3, else the default. The app setting cloth.settleFrameMs (25, 5-200) is not in a scene.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HS2Next.Save;
using Newtonsoft.Json.Linq;

namespace HS2Next.Scenes.Cloth
{
    /// <summary>Where a value lives: a cloth entry's values (Part), a chain entry's (Chain), the scene's block (Scene), (7.3a) a look entry's values (Look: a garment
    /// renderer's tear look, `looks[i].values`, cloth or not), (7.4) the scene block's wind (Wind, SceneClothWind).</summary>
    public enum ClothValueScope { Part, Chain, Scene, Look, Wind }

    /// <summary>The form of a value.</summary>
    public enum ClothValueType { Float, Int, Bool, Choice, Pair }

    /// <summary>One value: its name, scope, form, limits, choices and default (null for the layer, whose default is by kind, and for maxSubsteps, 4 x substeps).</summary>
    public sealed class ClothValueRow
    {
        public readonly string Name;
        public readonly ClothValueScope Scope;
        public readonly ClothValueType Type;
        public readonly float Min, Max;
        public readonly IReadOnlyList<string> Choices;
        readonly JToken def;

        internal ClothValueRow(string name, ClothValueScope scope, ClothValueType type, float min, float max, JToken def, string[] choices = null)
        {
            Name = name;
            Scope = scope;
            Type = type;
            Min = min;
            Max = max;
            this.def = def;
            Choices = choices ?? Array.Empty<string>();
        }

        /// <summary>A copy of the default, or null when it depends on the part or on another value.</summary>
        public JToken Default => def?.DeepClone();

        public override string ToString() => Name;
    }

    /// <summary>A part's values as they act.</summary>
    public sealed class ClothPartValues
    {
        public float MaxDistance = ClothValues.DefaultMaxDistance, StretchLimit = ClothValues.DefaultStretchLimit;
        public bool SeamWeld = true, InnerFaces = true, IslandAttach = true;
        public float StretchCompliance, BendCompliance = ClothValues.DefaultBendCompliance, GrabCompliance = ClothValues.DefaultGrabCompliance, SeamCompliance;
        public float Damping = ClothValues.DefaultDamping, StaticFriction = ClothValues.DefaultStaticFriction, KineticFriction = ClothValues.DefaultKineticFriction;
        public float Thickness = ClothValues.DefaultThickness;
        /// <summary><see cref="ClothValues.SelfAuto"/>, <see cref="ClothValues.SelfOn"/> or <see cref="ClothValues.SelfOff"/>.</summary>
        public string SelfCollision = ClothValues.SelfOff;
        public int Layer = 1;
        public float LayerGap = ClothValues.DefaultLayerGap, GravityScale = 1f;
        public int SettleSteps = ClothValues.DefaultSettleSteps;
        /// <summary>The drape tools' values: the copy holds a back side; the worn garments that are not cloth are lower layers; the shrink of edit solves (on the edges whose two
        /// ends moved at least <see cref="ShrinkMoved"/> from the source, or on every edge), the share of a compressed edge's error left uncorrected, the reach of a weight re-paint.</summary>
        public bool DoubleSided, AvoidOthers, ShrinkMovedOnly = true;
        public float Shrink = ClothValues.DefaultShrink, ShrinkMoved = ClothValues.DefaultShrinkMoved, Compression = ClothValues.DefaultCompression, WeightReach = ClothValues.DefaultWeightReach;
        /// <summary>(7.3) Tearing: the garment tears by stretch in the drape sessions (armed; off by default), the stretch ratio at which an edge breaks, how far a tear's sides
        /// are moved apart (units).</summary>
        public bool Tearable;
        public float TearLimit = ClothValues.DefaultTearLimit, TearOpen = ClothValues.DefaultTearOpen;
        /// <summary>(7.3a) A stretch tear runs from its tip (the kernel's preference key from the gesture's tip flags); the amount a «Quick tear» click makes (0-1).</summary>
        public bool TearRuns = false;
        public float Damage = ClothValues.DefaultDamage;

        /// <summary>Self-collision in a settle (true) or in a live solve (false).</summary>
        public bool SelfCollides(bool settle) => SelfCollision == ClothValues.SelfOn || (SelfCollision == ClothValues.SelfAuto && settle);
    }

    /// <summary>
    /// (7.4) A chain part's live values as they act: multipliers over the values mapped from the part's DynamicBone values (shape × k, angle × θ,
    /// damping × c, inertia × μ, gravity × HS2's force and gravity, radius × r), sag (an extra real gravity, × 98.1 units/s²), the lateral constraints' strength, free band and
    /// the bundle rule's reach, the wind response K (/s), the speed limit (units/s, 0 = off) and the two collision switches.
    /// </summary>
    public sealed class ClothChainValues
    {
        public float Shape = ClothValues.DefaultShape, Angle = ClothValues.DefaultAngle, Damping = ClothValues.DefaultChainDamping, Inertia = ClothValues.DefaultInertia;
        public float Gravity = ClothValues.DefaultGravity, Sag = ClothValues.DefaultSag, Radius = ClothValues.DefaultRadius;
        public float Lateral = ClothValues.DefaultLateral, LateralBand = ClothValues.DefaultLateralBand, LateralReach = ClothValues.DefaultLateralReach;
        public float WindResponse = ClothValues.DefaultWindResponse, MaxSpeed = ClothValues.DefaultMaxSpeed;
        public bool CollideBody = true, CollideClothes = true;

        /// <summary>A copy.</summary>
        public ClothChainValues Clone() => (ClothChainValues)MemberwiseClone();
    }

    /// <summary>(7.4) The scene's wind as it acts: clamped into its limits.</summary>
    public sealed class ClothWindValues
    {
        public float Speed = SceneClothWind.DefaultSpeed, Yaw = SceneClothWind.DefaultYaw, Pitch = SceneClothWind.DefaultPitch, Gust = SceneClothWind.DefaultGust;
        public float GustPeriod = SceneClothWind.DefaultGustPeriod, Turbulence = SceneClothWind.DefaultTurbulence, Scale = SceneClothWind.DefaultScale;
        public int Seed = SceneClothWind.DefaultSeed;
        public bool Map = SceneClothWind.DefaultMap;

        /// <summary>True when the scene's own wind blows (speed above 0). The map's zones are the runtime's: they join only with <see cref="Map"/> on.</summary>
        public bool On => Speed > 0f;

        /// <summary>A copy.</summary>
        public ClothWindValues Clone() => (ClothWindValues)MemberwiseClone();
    }

    /// <summary>
    /// (7.3a) A garment renderer's tear look as it acts: the mark on or off, the fray's width, the threads' share, spacing and length spread, the
    /// ragged edge's amplitude and feature size, the edge's tint and band (lengths in units), «Fray the hems» and the renderer's look seed.
    /// </summary>
    public sealed class ClothLookValues
    {
        public bool Look = true;
        public float FrayWidth = ClothValues.DefaultFrayWidth, Threads = ClothValues.DefaultThreads, ThreadPitch = ClothValues.DefaultThreadPitch, ThreadLength = ClothValues.DefaultThreadLength;
        public float Ragged = ClothValues.DefaultRagged, RaggedSize = ClothValues.DefaultRaggedSize, EdgeTint = ClothValues.DefaultEdgeTint, EdgeBand = ClothValues.DefaultEdgeBand;
        public bool FrayHems;
        /// <summary>1-16,777,215; by default the renderer's (ClothValues.LookSeedOf).</summary>
        public int Seed = 1;

        /// <summary>R = 3 · frayWidth + 2 · ragged + edgeBand (7.3 step 3): beyond it a pixel is untouched. In double, rounded once.</summary>
        public float Reach => (float)ReachD;

        double ReachD => 3.0 * FrayWidth + 2.0 * Ragged + EdgeBand;

        /// <summary>DMax = R + 0.05 (6.3): the reach the look stream's distances are computed for. In double from the same values, rounded once.</summary>
        public float DMax => (float)(ReachD + ClothValues.LookReachMargin);

        /// <summary>The seed's offset in the noise, `_HS2TearMisc.x` = seed × 0.000731 (in double, rounded once).</summary>
        public float SeedOffset => (float)(Seed * 0.000731);

        /// <summary>
        /// (7.3a, the lead's ruling of 19:53 "small holes stay small") A small hole's scale: sigma = min(1, r / (2 · ragged + frayWidth)), 1 when that sum is 0 (a tear's edge
        /// has sigma 1). The look's lengths at a pixel a hole decides are multiplied by it, so a hole smaller than the fringe keeps its size. A hole of no radius (r ≤ 0) has
        /// sigma 0 and no effect (<see cref="HoleDistance(double, double, double, double)"/> gives +∞). In double.
        /// </summary>
        public static double HoleScale(double r, double ragged, double frayWidth)
        {
            if (!(r > 0)) return 0.0;
            double s = 2.0 * ragged + frayWidth;
            if (!(s > 0)) return 1.0;
            return Math.Min(1.0, r / s);
        }

        /// <summary>The hole scale of a hole of radius <paramref name="r"/> under these values (<see cref="HoleScale(double, double, double)"/>).</summary>
        public double HoleScale(double r) => HoleScale(r, Ragged, FrayWidth);

        /// <summary>
        /// (7.3a, the lead's ruling of 19:53) A small hole's normalized distance: (|p - c| - r) / sigma for a point <paramref name="centreDistance"/> = |p - c| from the
        /// centre of a hole of radius <paramref name="r"/> (sigma = <see cref="HoleScale(double, double, double)"/>); +∞ for a hole of no radius. Compared with a tear's edge
        /// distance d and with the reach R (unscaled) as they are: the per-pixel function and the reveal read this one formula. In double.
        /// </summary>
        public static double HoleDistance(double centreDistance, double r, double ragged, double frayWidth)
        {
            double sigma = HoleScale(r, ragged, frayWidth);
            return sigma > 0 ? (centreDistance - r) / sigma : double.PositiveInfinity;
        }

        /// <summary>The normalized distance of a point <paramref name="centreDistance"/> from a hole's centre under these values (<see cref="HoleDistance(double, double, double, double)"/>).</summary>
        public double HoleDistance(double centreDistance, double r) => HoleDistance(centreDistance, r, Ragged, FrayWidth);

        /// <summary>
        /// The look's uniforms in order (7.2; the bake's look record, 15.4): `_HS2TearFray` = (frayWidth, threadPitch, threads, threadLength), `_HS2TearRag` = (ragged,
        /// raggedSize, edgeTint, edgeBand), `_HS2TearMisc` = (seed offset, <paramref name="holes"/>, 0, 0). 12 floats.
        /// </summary>
        public float[] Uniforms(int holes) => new[] { FrayWidth, ThreadPitch, Threads, ThreadLength, Ragged, RaggedSize, EdgeTint, EdgeBand, SeedOffset, (float)holes, 0f, 0f };

        /// <summary>A copy.</summary>
        public ClothLookValues Clone() => (ClothLookValues)MemberwiseClone();
    }

    /// <summary>The scene's values as they act.</summary>
    public sealed class ClothSceneValues
    {
        public float Voxel = SceneClothWorld.DefaultVoxel, SkinOffset = SceneClothWorld.DefaultSkinOffset;
        public int Substeps = SceneClothWorld.DefaultSubsteps, MaxSubsteps = SceneClothWorld.DefaultMaxSubsteps;
        public string Floor = SceneClothWorld.FloorMap;
        public bool Others = true;
        public float JumpDistance = SceneClothWorld.DefaultJumpDistance;
        public bool ResettleAuto;
    }

    public static class ClothValues
    {
        // ---------- names ----------
        public const string MaxDistance = "maxDistance", StretchLimit = "stretchLimit", SeamWeld = "seamWeld", InnerFaces = "innerFaces", IslandAttach = "islandAttach";
        public const string StretchCompliance = "stretchCompliance", BendCompliance = "bendCompliance", GrabCompliance = "grabCompliance", SeamCompliance = "seamCompliance";
        public const string Damping = "damping", Friction = "friction", Thickness = "thickness", SelfCollision = "selfCollision", Layer = "layer", LayerGap = "layerGap";
        public const string GravityScale = "gravityScale", SettleSteps = "settleSteps";
        public const string DoubleSided = "doubleSided", AvoidOthers = "avoidOthers", Shrink = "shrink", ShrinkMovedOnly = "shrinkMovedOnly", ShrinkMoved = "shrinkMoved";
        public const string Compression = "compression", WeightReach = "weightReach";
        public const string Tearable = "tearable", TearLimit = "tearLimit", TearOpen = "tearOpen";
        public const string TearRuns = "tearRuns", Damage = "damage";
        /// <summary>(7.3a) The look values (scope Look).</summary>
        public const string LookOn = "look", FrayWidth = "frayWidth", Threads = "threads", ThreadPitch = "threadPitch", ThreadLength = "threadLength", Ragged = "ragged";
        public const string RaggedSize = "raggedSize", EdgeTint = "edgeTint", EdgeBand = "edgeBand", FrayHems = "frayHems", LookSeed = "seed";
        /// <summary>7.1's chain values: no longer in the table since 7.4 (a file's are unknown members, kept and not applied).</summary>
        public const string ChainBend = "chainBend", ChainReach = "chainReach", ChainRadius = "chainRadius";
        /// <summary>(7.4) The chain values (scope Chain); their damping is named <see cref="Damping"/> as a part's.</summary>
        public const string Shape = "shape", Angle = "angle", Inertia = "inertia", Gravity = "gravity", Sag = "sag", Radius = "radius";
        public const string Lateral = "lateral", LateralBand = "lateralBand", LateralReach = "lateralReach", WindResponse = "windResponse", MaxSpeed = "maxSpeed";
        public const string CollideBody = "collideBody", CollideClothes = "collideClothes";
        /// <summary>(7.4) The wind values (scope Wind, the members of SceneClothWind; 9).</summary>
        public const string WindSpeed = SceneClothWind.SpeedName, WindYaw = SceneClothWind.YawName, WindPitch = SceneClothWind.PitchName, WindGust = SceneClothWind.GustName;
        public const string WindGustPeriod = SceneClothWind.GustPeriodName, WindTurbulence = SceneClothWind.TurbulenceName, WindScale = SceneClothWind.ScaleName;
        public const string WindSeed = SceneClothWind.SeedName, WindMap = SceneClothWind.MapName;
        public const string Voxel = "voxel", SkinOffset = "skinOffset", Substeps = "substeps", MaxSubsteps = "maxSubsteps", Floor = "floor", Others = "others", JumpDistance = "jumpDistance";
        public const string ResettleAuto = "resettleAuto";

        public const string SelfAuto = "auto", SelfOn = "on", SelfOff = "off";

        // ---------- defaults ----------
        public const float DefaultMaxDistance = 0.5f, DefaultStretchLimit = 0.1f, DefaultBendCompliance = 1e-3f, DefaultGrabCompliance = 1e-7f, DefaultDamping = 2f;
        public const float DefaultStaticFriction = 0.7f, DefaultKineticFriction = 0.6f, DefaultThickness = 0.01f, DefaultLayerGap = 0.01f;
        public const int DefaultSettleSteps = 1200, MaxSettleSteps = 4800;
        public const float DefaultShrink = 0f, DefaultShrinkMoved = 0.02f, DefaultCompression = 0.9f, DefaultWeightReach = 0.3f;
        public const float DefaultTearLimit = 3f, MinTearLimit = 1.05f, MaxTearLimit = 40f, DefaultTearOpen = 0.1f, MaxTearOpen = 0.5f;
        /// <summary>(7.3a) A «Quick tear» click's amount by default.</summary>
        public const float DefaultDamage = 0.5f;
        /// <summary>(7.3a) The look's defaults, the preset «Bold» (the owner's ZQ84), and their upper limits (lower: 0, but threadPitch 0.002 and
        /// raggedSize 0.01; edgeTint -1).</summary>
        public const float DefaultFrayWidth = 0.10f, DefaultThreads = 0.55f, DefaultThreadPitch = 0.02f, DefaultThreadLength = 0.7f, DefaultRagged = 0.10f, DefaultRaggedSize = 0.25f;
        /// <summary>(7.3a) The edge band is 0 by default and in «Fine» (the owner's trial fix F3, the lead's ruling R1 of 2026-11-14: the band read as a dark outline); the
        /// slider «Edge band (mm)» still sets it.</summary>
        public const float DefaultEdgeTint = 0.25f, DefaultEdgeBand = 0f;
        public const float MaxFrayWidth = 0.30f, MinThreadPitch = 0.002f, MaxThreadPitch = 0.05f, MaxRagged = 0.15f, MinRaggedSize = 0.01f, MaxRaggedSize = 1.0f, MaxEdgeBand = 0.05f;
        /// <summary>(7.3a) The preset «Fine» (the close-up look, S0-6).</summary>
        public const float FineFrayWidth = 0.03f, FineThreads = 0.6f, FineThreadPitch = 0.006f, FineThreadLength = 0.6f, FineRagged = 0.02f, FineRaggedSize = 0.06f;
        public const float FineEdgeTint = 0.15f, FineEdgeBand = 0f;
        /// <summary>(7.3a) A look seed's limits (24 bits, never 0).</summary>
        public const int MinLookSeed = 1, MaxLookSeed = 16777215;
        /// <summary>(7.3a) DMax = R + this.</summary>
        public const double LookReachMargin = 0.05;
        /// <summary>(7.3a) The presets' names.</summary>
        public const string PresetBold = "bold", PresetFine = "fine";
        /// <summary>7.1's chain defaults (the minimal chain's, until it is replaced).</summary>
        public const float DefaultChainBend = 1e-3f, DefaultChainReach = 0.2f, DefaultChainRadius = 0.01f;
        /// <summary>(7.4) The chain values' defaults (11.3; the owner's trial values replace them before 7.4 closes, ZQ105) and their limits (lower 0 but lateralReach 1).</summary>
        public const float DefaultShape = 1f, DefaultAngle = 1f, DefaultChainDamping = 1f, DefaultInertia = 1f, DefaultGravity = 1f, DefaultSag = 0f, DefaultRadius = 1f;
        public const float DefaultLateral = 0.5f, DefaultLateralBand = 0.25f, DefaultLateralReach = 2f, DefaultWindResponse = 15f, DefaultMaxSpeed = 0f;
        public const float MaxShape = 4f, MaxAngle = 2f, MaxChainDamping = 4f, MaxInertia = 2f, MaxGravity = 3f, MaxSag = 1f, MaxRadius = 4f;
        public const float MaxLateral = 1f, MaxLateralBand = 0.5f, MinLateralReach = 1f, MaxLateralReach = 4f, MaxWindResponse = 100f, MaxChainSpeed = 200f;
        /// <summary>(7.4) The wind's limits (9; yaw is not limited there: a turn either way), and the speed the panel's wind switch sets (3 m/s, 18.2).</summary>
        public const float MaxWindSpeed = 200f, MinWindYaw = -360f, MaxWindYaw = 360f, MinWindPitch = -90f, MaxWindPitch = 90f, MaxWindGust = 1f;
        public const float MinWindGustPeriod = 0.5f, MaxWindGustPeriod = 20f, MaxWindTurbulence = 1f, MinWindScale = 1f, MaxWindScale = 50f, WindSwitchSpeed = 30f;
        public const int MinWindSeed = 0, MaxWindSeed = 65535;
        /// <summary>The fine voxel.</summary>
        public const float VoxelFine = 0.035f;
        /// <summary>The p99 error of a field at the default voxel and at the fine one (Step 0's Z4): the skin offset is at least twice it.</summary>
        public const float VoxelError = 0.0101f, VoxelFineError = 0.0065f;
        public const float MinSkinOffset = 0.015f, MaxSkinOffset = 0.05f;

        /// <summary>The app setting of a settle's time per frame (milliseconds; not in a scene).</summary>
        public const string SettleFrameMsKey = "cloth.settleFrameMs";
        public const int SettleFrameMsDefault = 25, SettleFrameMsMin = 5, SettleFrameMsMax = 200;

        static readonly string[] selfModes = { SelfAuto, SelfOn, SelfOff };

        static JValue F(float f) => new JValue(double.Parse(JsonText.F32(f), NumberStyles.Float, CultureInfo.InvariantCulture));
        static JArray Pair(float a, float b) => new JArray(F(a), F(b));

        static readonly ClothValueRow[] rows =
        {
            new ClothValueRow(MaxDistance, ClothValueScope.Part, ClothValueType.Float, 0f, 5f, F(DefaultMaxDistance)),
            new ClothValueRow(StretchLimit, ClothValueScope.Part, ClothValueType.Float, 0f, 1f, F(DefaultStretchLimit)),
            new ClothValueRow(SeamWeld, ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, new JValue(true)),
            new ClothValueRow(InnerFaces, ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, new JValue(true)),
            new ClothValueRow(IslandAttach, ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, new JValue(true)),
            new ClothValueRow(StretchCompliance, ClothValueScope.Part, ClothValueType.Float, 0f, 1f, F(0f)),
            new ClothValueRow(BendCompliance, ClothValueScope.Part, ClothValueType.Float, 0f, 1f, F(DefaultBendCompliance)),
            new ClothValueRow(GrabCompliance, ClothValueScope.Part, ClothValueType.Float, 0f, 1f, F(DefaultGrabCompliance)),
            new ClothValueRow(SeamCompliance, ClothValueScope.Part, ClothValueType.Float, 0f, 1f, F(0f)),
            new ClothValueRow(Damping, ClothValueScope.Part, ClothValueType.Float, 0f, 20f, F(DefaultDamping)),
            new ClothValueRow(Friction, ClothValueScope.Part, ClothValueType.Pair, 0f, 2f, Pair(DefaultStaticFriction, DefaultKineticFriction)),
            new ClothValueRow(Thickness, ClothValueScope.Part, ClothValueType.Float, 0.002f, 0.05f, F(DefaultThickness)),
            new ClothValueRow(SelfCollision, ClothValueScope.Part, ClothValueType.Choice, 0f, 0f, new JValue(SelfOff), selfModes),
            new ClothValueRow(Layer, ClothValueScope.Part, ClothValueType.Int, 0f, 3f, null),
            new ClothValueRow(LayerGap, ClothValueScope.Part, ClothValueType.Float, 0f, 0.05f, F(DefaultLayerGap)),
            new ClothValueRow(GravityScale, ClothValueScope.Part, ClothValueType.Float, 0f, 2f, F(1f)),
            new ClothValueRow(SettleSteps, ClothValueScope.Part, ClothValueType.Int, 1f, MaxSettleSteps, new JValue(DefaultSettleSteps)),
            new ClothValueRow(DoubleSided, ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, new JValue(false)),
            new ClothValueRow(AvoidOthers, ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, new JValue(false)),
            new ClothValueRow(Shrink, ClothValueScope.Part, ClothValueType.Float, 0f, 0.3f, F(DefaultShrink)),
            new ClothValueRow(ShrinkMovedOnly, ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, new JValue(true)),
            new ClothValueRow(ShrinkMoved, ClothValueScope.Part, ClothValueType.Float, 0.005f, 0.5f, F(DefaultShrinkMoved)),
            new ClothValueRow(Compression, ClothValueScope.Part, ClothValueType.Float, 0f, 1f, F(DefaultCompression)),
            new ClothValueRow(WeightReach, ClothValueScope.Part, ClothValueType.Float, 0.01f, 2f, F(DefaultWeightReach)),
            new ClothValueRow(Tearable, ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, new JValue(false)),
            new ClothValueRow(TearLimit, ClothValueScope.Part, ClothValueType.Float, MinTearLimit, MaxTearLimit, F(DefaultTearLimit)),
            new ClothValueRow(TearOpen, ClothValueScope.Part, ClothValueType.Float, 0f, MaxTearOpen, F(DefaultTearOpen)),
            new ClothValueRow(TearRuns, ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, new JValue(false)),
            new ClothValueRow(Damage, ClothValueScope.Part, ClothValueType.Float, 0f, 1f, F(DefaultDamage)),
            new ClothValueRow(LookOn, ClothValueScope.Look, ClothValueType.Bool, 0f, 0f, new JValue(true)),
            new ClothValueRow(FrayWidth, ClothValueScope.Look, ClothValueType.Float, 0f, MaxFrayWidth, F(DefaultFrayWidth)),
            new ClothValueRow(Threads, ClothValueScope.Look, ClothValueType.Float, 0f, 1f, F(DefaultThreads)),
            new ClothValueRow(ThreadPitch, ClothValueScope.Look, ClothValueType.Float, MinThreadPitch, MaxThreadPitch, F(DefaultThreadPitch)),
            new ClothValueRow(ThreadLength, ClothValueScope.Look, ClothValueType.Float, 0f, 1f, F(DefaultThreadLength)),
            new ClothValueRow(Ragged, ClothValueScope.Look, ClothValueType.Float, 0f, MaxRagged, F(DefaultRagged)),
            new ClothValueRow(RaggedSize, ClothValueScope.Look, ClothValueType.Float, MinRaggedSize, MaxRaggedSize, F(DefaultRaggedSize)),
            new ClothValueRow(EdgeTint, ClothValueScope.Look, ClothValueType.Float, -1f, 1f, F(DefaultEdgeTint)),
            new ClothValueRow(EdgeBand, ClothValueScope.Look, ClothValueType.Float, 0f, MaxEdgeBand, F(DefaultEdgeBand)),
            new ClothValueRow(FrayHems, ClothValueScope.Look, ClothValueType.Bool, 0f, 0f, new JValue(false)),
            new ClothValueRow(LookSeed, ClothValueScope.Look, ClothValueType.Int, MinLookSeed, MaxLookSeed, null),
            new ClothValueRow(Shape, ClothValueScope.Chain, ClothValueType.Float, 0f, MaxShape, F(DefaultShape)),
            new ClothValueRow(Angle, ClothValueScope.Chain, ClothValueType.Float, 0f, MaxAngle, F(DefaultAngle)),
            new ClothValueRow(Damping, ClothValueScope.Chain, ClothValueType.Float, 0f, MaxChainDamping, F(DefaultChainDamping)),
            new ClothValueRow(Inertia, ClothValueScope.Chain, ClothValueType.Float, 0f, MaxInertia, F(DefaultInertia)),
            new ClothValueRow(Gravity, ClothValueScope.Chain, ClothValueType.Float, 0f, MaxGravity, F(DefaultGravity)),
            new ClothValueRow(Sag, ClothValueScope.Chain, ClothValueType.Float, 0f, MaxSag, F(DefaultSag)),
            new ClothValueRow(Radius, ClothValueScope.Chain, ClothValueType.Float, 0f, MaxRadius, F(DefaultRadius)),
            new ClothValueRow(Lateral, ClothValueScope.Chain, ClothValueType.Float, 0f, MaxLateral, F(DefaultLateral)),
            new ClothValueRow(LateralBand, ClothValueScope.Chain, ClothValueType.Float, 0f, MaxLateralBand, F(DefaultLateralBand)),
            new ClothValueRow(LateralReach, ClothValueScope.Chain, ClothValueType.Float, MinLateralReach, MaxLateralReach, F(DefaultLateralReach)),
            new ClothValueRow(WindResponse, ClothValueScope.Chain, ClothValueType.Float, 0f, MaxWindResponse, F(DefaultWindResponse)),
            new ClothValueRow(MaxSpeed, ClothValueScope.Chain, ClothValueType.Float, 0f, MaxChainSpeed, F(DefaultMaxSpeed)),
            new ClothValueRow(CollideBody, ClothValueScope.Chain, ClothValueType.Bool, 0f, 0f, new JValue(true)),
            new ClothValueRow(CollideClothes, ClothValueScope.Chain, ClothValueType.Bool, 0f, 0f, new JValue(true)),
            new ClothValueRow(Voxel, ClothValueScope.Scene, ClothValueType.Float, VoxelFine, SceneClothWorld.DefaultVoxel, F(SceneClothWorld.DefaultVoxel)),
            new ClothValueRow(SkinOffset, ClothValueScope.Scene, ClothValueType.Float, MinSkinOffset, MaxSkinOffset, F(SceneClothWorld.DefaultSkinOffset)),
            new ClothValueRow(Substeps, ClothValueScope.Scene, ClothValueType.Int, 4f, 16f, new JValue(SceneClothWorld.DefaultSubsteps)),
            new ClothValueRow(MaxSubsteps, ClothValueScope.Scene, ClothValueType.Int, 4f, 64f, null),
            new ClothValueRow(Floor, ClothValueScope.Scene, ClothValueType.Choice, 0f, 0f, new JValue(SceneClothWorld.FloorMap), SceneClothWorld.Floors.ToArray()),
            new ClothValueRow(Others, ClothValueScope.Scene, ClothValueType.Bool, 0f, 0f, new JValue(true)),
            new ClothValueRow(JumpDistance, ClothValueScope.Scene, ClothValueType.Float, 0.05f, 5f, F(SceneClothWorld.DefaultJumpDistance)),
            new ClothValueRow(ResettleAuto, ClothValueScope.Scene, ClothValueType.Bool, 0f, 0f, new JValue(SceneClothWorld.DefaultResettleAuto)),
            new ClothValueRow(WindSpeed, ClothValueScope.Wind, ClothValueType.Float, 0f, MaxWindSpeed, F(SceneClothWind.DefaultSpeed)),
            new ClothValueRow(WindYaw, ClothValueScope.Wind, ClothValueType.Float, MinWindYaw, MaxWindYaw, F(SceneClothWind.DefaultYaw)),
            new ClothValueRow(WindPitch, ClothValueScope.Wind, ClothValueType.Float, MinWindPitch, MaxWindPitch, F(SceneClothWind.DefaultPitch)),
            new ClothValueRow(WindGust, ClothValueScope.Wind, ClothValueType.Float, 0f, MaxWindGust, F(SceneClothWind.DefaultGust)),
            new ClothValueRow(WindGustPeriod, ClothValueScope.Wind, ClothValueType.Float, MinWindGustPeriod, MaxWindGustPeriod, F(SceneClothWind.DefaultGustPeriod)),
            new ClothValueRow(WindTurbulence, ClothValueScope.Wind, ClothValueType.Float, 0f, MaxWindTurbulence, F(SceneClothWind.DefaultTurbulence)),
            new ClothValueRow(WindScale, ClothValueScope.Wind, ClothValueType.Float, MinWindScale, MaxWindScale, F(SceneClothWind.DefaultScale)),
            new ClothValueRow(WindSeed, ClothValueScope.Wind, ClothValueType.Int, MinWindSeed, MaxWindSeed, new JValue(SceneClothWind.DefaultSeed)),
            new ClothValueRow(WindMap, ClothValueScope.Wind, ClothValueType.Bool, 0f, 0f, new JValue(SceneClothWind.DefaultMap)),
        };

        // (7.4) a row by scope and name (two scopes may use one name), and the first row of each name (the lookups by name alone)
        static readonly Dictionary<(ClothValueScope, string), ClothValueRow> byScope = rows.ToDictionary(r => (r.Scope, r.Name));
        static readonly Dictionary<string, ClothValueRow> byName = FirstByName();

        static Dictionary<string, ClothValueRow> FirstByName()
        {
            var d = new Dictionary<string, ClothValueRow>(StringComparer.Ordinal);
            foreach (var r in rows) if (!d.ContainsKey(r.Name)) d[r.Name] = r;
            return d;
        }

        /// <summary>Every row, in the order they are written.</summary>
        public static IReadOnlyList<ClothValueRow> Rows => rows;

        /// <summary>The names of a scope, in the order they are written.</summary>
        public static IReadOnlyList<string> Names(ClothValueScope scope) => rows.Where(r => r.Scope == scope).Select(r => r.Name).ToList();

        /// <summary>The first row of <paramref name="name"/> in the table (of two scopes using one name: the part's damping, the look's seed), or null.</summary>
        public static ClothValueRow Row(string name) => name != null && byName.TryGetValue(name, out var r) ? r : null;

        /// <summary>(7.4) The row of <paramref name="name"/> in <paramref name="scope"/>, or null.</summary>
        public static ClothValueRow Row(string name, ClothValueScope scope) => name != null && byScope.TryGetValue((scope, name), out var r) ? r : null;

        /// <summary>The scope of the first row of <paramref name="name"/>, or null for no value.</summary>
        public static ClothValueScope? ScopeOf(string name) => Row(name)?.Scope;

        /// <summary>A layer's default by the part's kind.</summary>
        public static int DefaultLayer(string partKey)
        {
            switch (ClothPartKeys.KindOf(partKey))
            {
                case ClothPartKeys.Kind.Clothes:
                    switch (ClothPartKeys.ClothesIndex(partKey))
                    {
                        case (int)ClothesKind.InnerTop:
                        case (int)ClothesKind.InnerBottom:
                        case (int)ClothesKind.Pantyhose:
                        case (int)ClothesKind.Socks:
                            return 0;
                        default:
                            return 1;
                    }
                case ClothPartKeys.Kind.Accessory:
                case ClothPartKeys.Kind.Hair:
                    return 2;
                default:
                    return 1;
            }
        }

        /// <summary>The skin offset's floor at <paramref name="voxel"/>: 0.015 and twice the voxel's error.</summary>
        public static float SkinOffsetFloor(float voxel) => Math.Max(MinSkinOffset, 2f * (voxel == VoxelFine ? VoxelFineError : VoxelError));

        /// <summary>The default of <paramref name="name"/> (a copy): for a part's layer by <paramref name="partKey"/>, for maxSubsteps 4 x <paramref name="substeps"/>, (7.3a)
        /// for a look's seed the renderer's (<see cref="LookSeedOf"/> of <paramref name="partKey"/> and <paramref name="renderer"/>); null for no value.</summary>
        public static JToken DefaultOf(string name, string partKey = null, int substeps = SceneClothWorld.DefaultSubsteps, string renderer = null) =>
            DefaultOfRow(Row(name), partKey, substeps, renderer);

        /// <summary>(7.4) As <see cref="DefaultOf"/> for the row of <paramref name="name"/> in <paramref name="scope"/> (a chain's damping, the wind's seed).</summary>
        public static JToken DefaultIn(ClothValueScope scope, string name, string partKey = null, int substeps = SceneClothWorld.DefaultSubsteps, string renderer = null) =>
            DefaultOfRow(Row(name, scope), partKey, substeps, renderer);

        static JToken DefaultOfRow(ClothValueRow r, string partKey, int substeps, string renderer)
        {
            if (r == null) return null;
            if (r.Scope == ClothValueScope.Part && r.Name == Layer) return new JValue(DefaultLayer(partKey));
            if (r.Scope == ClothValueScope.Scene && r.Name == MaxSubsteps) return new JValue(4 * substeps);
            if (r.Scope == ClothValueScope.Look && r.Name == LookSeed) return new JValue(LookSeedOf(partKey, renderer));
            return r.Default;
        }

        /// <summary>
        /// (7.3a) A renderer's look seed by default: the low 24 bits of the 32-bit FNV-1a of the UTF-8 text "&lt;part&gt;/&lt;renderer&gt;" (the part key in its canonical
        /// form when it names a part, else as given; a null renderer as ""), 1 when those bits are 0.
        /// </summary>
        public static int LookSeedOf(string partKey, string renderer)
        {
            string text = (ClothPartKeys.Canonical(partKey) ?? partKey ?? "") + "/" + (renderer ?? "");
            uint h = 2166136261u;
            foreach (byte b in System.Text.Encoding.UTF8.GetBytes(text))
            {
                h ^= b;
                h = unchecked(h * 16777619u);
            }
            int s = (int)(h & 0xFFFFFFu);
            return s == 0 ? 1 : s;
        }

        /// <summary>(7.3a) The eight look values a preset sets (not `look`, `frayHems` or `seed`): <see cref="PresetBold"/> (the defaults) or <see cref="PresetFine"/>; null
        /// for another name. Set them with <see cref="SetMany(ClothValueSet, JObject, string, string, ClothValueScope, out bool)"/> (the defaults leave the file).</summary>
        public static JObject LookPreset(string name)
        {
            bool bold = string.Equals(name, PresetBold, StringComparison.Ordinal);
            if (!bold && !string.Equals(name, PresetFine, StringComparison.Ordinal)) return null;
            return new JObject
            {
                [FrayWidth] = F(bold ? DefaultFrayWidth : FineFrayWidth),
                [Threads] = F(bold ? DefaultThreads : FineThreads),
                [ThreadPitch] = F(bold ? DefaultThreadPitch : FineThreadPitch),
                [ThreadLength] = F(bold ? DefaultThreadLength : FineThreadLength),
                [Ragged] = F(bold ? DefaultRagged : FineRagged),
                [RaggedSize] = F(bold ? DefaultRaggedSize : FineRaggedSize),
                [EdgeTint] = F(bold ? DefaultEdgeTint : FineEdgeTint),
                [EdgeBand] = F(bold ? DefaultEdgeBand : FineEdgeBand),
            };
        }

        // ---------- reading tokens ----------

        static bool IsNumber(JToken t) => t != null && (t.Type == JTokenType.Integer || t.Type == JTokenType.Float);

        static bool TryFloat(JToken t, out float f)
        {
            f = 0f;
            if (!IsNumber(t)) return false;
            double d = t.Value<double>();
            f = (float)d;
            return !float.IsNaN(f) && !float.IsInfinity(f);
        }

        static bool TryInt(JToken t, out int i)
        {
            i = 0;
            if (!IsNumber(t)) return false;
            double d = t.Value<double>();
            if (d != Math.Floor(d) || d < int.MinValue || d > int.MaxValue) return false;
            i = (int)d;
            return true;
        }

        static bool TryPair(JToken t, out float a, out float b)
        {
            a = b = 0f;
            return t is JArray arr && arr.Count == 2 && TryFloat(arr[0], out a) && TryFloat(arr[1], out b);
        }

        static string Lim(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>What stops <paramref name="value"/> as <paramref name="name"/> on its own (its form, its limits), or null. The rules between two values are
        /// <see cref="CrossProblem"/>'s.</summary>
        public static string Check(string name, JToken value) => CheckRow(Row(name), name, value);

        /// <summary>(7.4) As <see cref="Check(string, JToken)"/> for the row of <paramref name="name"/> in <paramref name="scope"/>.</summary>
        public static string Check(string name, ClothValueScope scope, JToken value) => CheckRow(Row(name, scope), name, value);

        static string CheckRow(ClothValueRow r, string name, JToken value)
        {
            if (r == null) return "no value " + name;
            switch (r.Type)
            {
                case ClothValueType.Float:
                {
                    if (!TryFloat(value, out float f)) return name + " is a finite number";
                    if (r.Scope == ClothValueScope.Scene && r.Name == Voxel)
                        return f == VoxelFine || f == SceneClothWorld.DefaultVoxel ? null : ClothFindings.Limit + ": voxel is " + Lim(VoxelFine) + " or " + Lim(SceneClothWorld.DefaultVoxel);
                    return f >= r.Min && f <= r.Max ? null : ClothFindings.Limit + ": " + name + " is from " + Lim(r.Min) + " to " + Lim(r.Max);
                }
                case ClothValueType.Int:
                {
                    if (!TryInt(value, out int i)) return name + " is a whole number";
                    return i >= r.Min && i <= r.Max ? null : ClothFindings.Limit + ": " + name + " is from " + Lim(r.Min) + " to " + Lim(r.Max);
                }
                case ClothValueType.Bool:
                    return value != null && value.Type == JTokenType.Boolean ? null : name + " is true or false";
                case ClothValueType.Choice:
                    return value != null && value.Type == JTokenType.String && r.Choices.Contains(value.Value<string>()) ? null : name + " is one of " + string.Join(", ", r.Choices);
                default:
                {
                    if (!TryPair(value, out float s, out float k)) return name + " is [static, kinetic], two numbers";
                    if (s < r.Min || s > r.Max || k < r.Min || k > r.Max) return ClothFindings.Limit + ": each friction is from " + Lim(r.Min) + " to " + Lim(r.Max);
                    return k <= s ? null : ClothFindings.Limit + ": the kinetic friction is not above the static one";
                }
            }
        }

        /// <summary>The rule between two scene values that <paramref name="w"/> breaks, or null: the skin offset at least twice the voxel's error, maxSubsteps from substeps to 4 x substeps.</summary>
        public static string CrossProblem(SceneClothWorld w)
        {
            if (w == null) return null;
            float floor = SkinOffsetFloor(w.Voxel);
            if (w.SkinOffset < floor)
                return ClothFindings.Limit + ": skinOffset " + Lim(w.SkinOffset) + " is below " + Lim(floor) + ", twice the field's error at voxel " + Lim(w.Voxel);
            if (w.MaxSubsteps.HasValue && (w.MaxSubsteps.Value < w.Substeps || w.MaxSubsteps.Value > 4 * w.Substeps))
                return ClothFindings.Limit + ": maxSubsteps is from substeps (" + w.Substeps.ToString(CultureInfo.InvariantCulture) + ") to 4 x substeps (" +
                    (4 * w.Substeps).ToString(CultureInfo.InvariantCulture) + ")";
            return null;
        }

        static bool SameValue(ClothValueRow r, JToken a, JToken b)
        {
            if (a == null || b == null) return a == null && b == null;
            switch (r.Type)
            {
                case ClothValueType.Float: return TryFloat(a, out float x) && TryFloat(b, out float y) && x == y;
                case ClothValueType.Int: return TryInt(a, out int i) && TryInt(b, out int j) && i == j;
                case ClothValueType.Bool: return a.Type == JTokenType.Boolean && b.Type == JTokenType.Boolean && a.Value<bool>() == b.Value<bool>();
                case ClothValueType.Choice: return a.Type == JTokenType.String && b.Type == JTokenType.String && a.Value<string>() == b.Value<string>();
                default: return TryPair(a, out float s1, out float k1) && TryPair(b, out float s2, out float k2) && s1 == s2 && k1 == k2;
            }
        }

        /// <summary>The canonical token of a value already checked: floats as their float32 text reads, whole numbers as integers.</summary>
        static JToken Canonical(ClothValueRow r, JToken v)
        {
            switch (r.Type)
            {
                case ClothValueType.Float: TryFloat(v, out float f); return F(f);
                case ClothValueType.Int: TryInt(v, out int i); return new JValue(i);
                case ClothValueType.Pair: TryPair(v, out float s, out float k); return Pair(s, k);
                default: return v.DeepClone();
            }
        }

        // ---------- part and chain values ----------

        /// <summary>
        /// Sets <paramref name="name"/>, a value of <paramref name="scope"/> (Part: a cloth entry's, Chain: a chain entry's), on <paramref name="set"/> from a JSON value: a value equal
        /// to its default (for the layer: the default of <paramref name="partKey"/>'s kind) or JSON null takes the member out. Equal to the table default, not to a value the
        /// garment definition carries (HNCG sections 3 and 4): this app writes no definition values, so an entry cannot override such a value back to the table default. The
        /// members are kept in the order the rows give, any other member after them in its order. Returns what stops it (a text that names cloth.limit when a limit does), or null; <paramref name="changed"/> says whether the set changed.
        /// </summary>
        public static string Set(ClothValueSet set, string name, JToken value, string partKey, ClothValueScope scope, out bool changed)
        {
            changed = false;
            if (set == null) throw new ArgumentNullException(nameof(set));
            if (scope == ClothValueScope.Scene || scope == ClothValueScope.Wind) return "the scene's values are set on the scene's block";
            return SetIn(set, new[] { new KeyValuePair<string, JToken>(name, value) }, partKey, null, scope, out changed);
        }

        /// <summary>Sets every member of <paramref name="values"/> on <paramref name="set"/> as <see cref="Set(ClothValueSet, string, JToken, string, ClothValueScope, out bool)"/> does, all or nothing,
        /// the values of one <paramref name="scope"/> (Part or Chain) only.</summary>
        public static string SetMany(ClothValueSet set, JObject values, string partKey, ClothValueScope scope, out bool changed)
        {
            changed = false;
            if (set == null) throw new ArgumentNullException(nameof(set));
            if (values == null) return "values is an object";
            if (scope == ClothValueScope.Scene || scope == ClothValueScope.Wind) return "the scene's values are set on the scene's block";
            return SetIn(set, values.Properties().Select(p => new KeyValuePair<string, JToken>(p.Name, p.Value)), partKey, null, scope, out changed);
        }

        /// <summary>(7.3a) As <see cref="SetMany(ClothValueSet, JObject, string, ClothValueScope, out bool)"/> for a look entry's values: <paramref name="renderer"/> with
        /// <paramref name="partKey"/> gives the look seed's default (a seed equal to the renderer's own leaves the file).</summary>
        public static string SetMany(ClothValueSet set, JObject values, string partKey, string renderer, ClothValueScope scope, out bool changed)
        {
            changed = false;
            if (set == null) throw new ArgumentNullException(nameof(set));
            if (values == null) return "values is an object";
            if (scope == ClothValueScope.Scene || scope == ClothValueScope.Wind) return "the scene's values are set on the scene's block";
            return SetIn(set, values.Properties().Select(p => new KeyValuePair<string, JToken>(p.Name, p.Value)), partKey, renderer, scope, out changed);
        }

        static string ScopeText(ClothValueScope s) =>
            s == ClothValueScope.Scene ? "the scene" : s == ClothValueScope.Chain ? "a chain" : s == ClothValueScope.Look ? "a garment's tear look" :
            s == ClothValueScope.Wind ? "the scene's wind" : "a cloth part";

        static string SetIn(ClothValueSet set, IEnumerable<KeyValuePair<string, JToken>> changes, string partKey, string renderer, ClothValueScope scope, out bool changed)
        {
            changed = false;
            var held = new Dictionary<string, JToken>(StringComparer.Ordinal);
            foreach (var m in set.Members) held[m.Key] = m.Value;
            foreach (var c in changes)
            {
                var r = Row(c.Key, scope);
                if (r == null)
                {
                    var other = Row(c.Key);
                    return other == null ? "no value " + c.Key : c.Key + " is a value of " + ScopeText(other.Scope);
                }
                if (c.Value == null || c.Value.Type == JTokenType.Null) { held.Remove(c.Key); continue; }
                string why = CheckRow(r, c.Key, c.Value);
                if (why != null) return why;
                if (SameValue(r, c.Value, DefaultOfRow(r, partKey, SceneClothWorld.DefaultSubsteps, renderer))) held.Remove(c.Key);
                else held[c.Key] = Canonical(r, c.Value);
            }
            var order = new List<KeyValuePair<string, JToken>>();
            foreach (var r in rows) if (r.Scope == scope && held.TryGetValue(r.Name, out var v)) order.Add(new KeyValuePair<string, JToken>(r.Name, v));
            foreach (var m in set.Members) if (Row(m.Key, scope) == null) if (held.TryGetValue(m.Key, out var v)) order.Add(new KeyValuePair<string, JToken>(m.Key, v));
            var before = set.ToJObject();
            set.SetMembers(order);
            changed = !JToken.DeepEquals(before, set.ToJObject());
            return null;
        }

        /// <summary>The token of <paramref name="name"/> in <paramref name="set"/> if it is of its form; out-of-limit values come back unclamped. Null when absent or of another form.</summary>
        static JToken Usable(ClothValueSet set, ClothValueRow r)
        {
            var t = set?.Get(r.Name);
            if (t == null) return null;
            switch (r.Type)
            {
                case ClothValueType.Float: return TryFloat(t, out _) ? t : null;
                case ClothValueType.Int: return TryInt(t, out _) ? t : null;
                case ClothValueType.Bool: return t.Type == JTokenType.Boolean ? t : null;
                case ClothValueType.Choice: return t.Type == JTokenType.String ? t : null;
                default: return TryPair(t, out _, out _) ? t : null;
            }
        }

        static void Report(FindingList f, string where, string name, string what)
        {
            f?.Info(ClothFindings.Range, string.IsNullOrEmpty(where) ? name : where + "." + name, what);
        }

        // The value of a row from the first set that holds it in its form; reports a member of another form and a value outside its limits.
        static JToken Pick(ClothValueRow r, FindingList f, string where, params ClothValueSet[] sets)
        {
            foreach (var s in sets)
            {
                var t = s?.Get(r.Name);
                if (t == null) continue;
                var u = Usable(s, r);
                if (u == null) { Report(f, where, r.Name, "a " + t.Type.ToString().ToLowerInvariant() + " is not a value of " + r.Name + "; kept, not applied"); continue; }
                string why = CheckRow(r, r.Name, u);
                if (why != null && why.StartsWith(ClothFindings.Limit, StringComparison.Ordinal)) Report(f, where, r.Name, why.Substring(ClothFindings.Limit.Length + 2) + "; kept, clamped when applied");
                else if (why != null) { Report(f, where, r.Name, why + "; kept, not applied"); continue; }
                return u;
            }
            return null;
        }

        static float Fl(ClothValueRow r, FindingList f, string where, float def, params ClothValueSet[] sets)
        {
            var t = Pick(r, f, where, sets);
            if (t == null) return def;
            TryFloat(t, out float v);
            return Math.Min(r.Max, Math.Max(r.Min, v));
        }

        static int In(ClothValueRow r, FindingList f, string where, int def, params ClothValueSet[] sets)
        {
            var t = Pick(r, f, where, sets);
            if (t == null) return def;
            TryInt(t, out int v);
            return (int)Math.Min(r.Max, Math.Max(r.Min, v));
        }

        static bool Bo(ClothValueRow r, FindingList f, string where, bool def, params ClothValueSet[] sets)
        {
            var t = Pick(r, f, where, sets);
            return t == null ? def : t.Value<bool>();
        }

        static string Ch(ClothValueRow r, FindingList f, string where, string def, params ClothValueSet[] sets)
        {
            var t = Pick(r, f, where, sets);
            return t == null || !r.Choices.Contains(t.Value<string>()) ? def : t.Value<string>();
        }

        /// <summary>
        /// A part's values as they act: each from <paramref name="entry"/>, else from the garment definition's values <paramref name="definition"/>, else (the layer) from the
        /// definition's section 3 <paramref name="definitionLayer"/>, else the default (the layer's by <paramref name="partKey"/>'s kind). A value outside its limits is clamped,
        /// a member of another form is not used; both are reported to <paramref name="findings"/> (cloth.range) at <paramref name="where"/>.
        /// </summary>
        public static ClothPartValues Part(ClothValueSet entry, ClothValueSet definition, int? definitionLayer, string partKey, FindingList findings = null, string where = null)
        {
            var v = new ClothPartValues();
            var s = new[] { entry, definition };
            v.MaxDistance = Fl(Row(MaxDistance), findings, where, v.MaxDistance, s);
            v.StretchLimit = Fl(Row(StretchLimit), findings, where, v.StretchLimit, s);
            v.SeamWeld = Bo(Row(SeamWeld), findings, where, v.SeamWeld, s);
            v.InnerFaces = Bo(Row(InnerFaces), findings, where, v.InnerFaces, s);
            v.IslandAttach = Bo(Row(IslandAttach), findings, where, v.IslandAttach, s);
            v.StretchCompliance = Fl(Row(StretchCompliance), findings, where, v.StretchCompliance, s);
            v.BendCompliance = Fl(Row(BendCompliance), findings, where, v.BendCompliance, s);
            v.GrabCompliance = Fl(Row(GrabCompliance), findings, where, v.GrabCompliance, s);
            v.SeamCompliance = Fl(Row(SeamCompliance), findings, where, v.SeamCompliance, s);
            v.Damping = Fl(Row(Damping), findings, where, v.Damping, s);
            var fr = Pick(Row(Friction), findings, where, s);
            if (fr != null)
            {
                TryPair(fr, out float st, out float kn);
                v.StaticFriction = Math.Min(2f, Math.Max(0f, st));
                v.KineticFriction = Math.Min(v.StaticFriction, Math.Min(2f, Math.Max(0f, kn)));
            }
            v.Thickness = Fl(Row(Thickness), findings, where, v.Thickness, s);
            v.SelfCollision = Ch(Row(SelfCollision), findings, where, v.SelfCollision, s);
            int layer = definitionLayer.HasValue ? Math.Min(3, Math.Max(0, definitionLayer.Value)) : DefaultLayer(partKey);
            v.Layer = In(Row(Layer), findings, where, layer, s);
            v.LayerGap = Fl(Row(LayerGap), findings, where, v.LayerGap, s);
            v.GravityScale = Fl(Row(GravityScale), findings, where, v.GravityScale, s);
            v.SettleSteps = In(Row(SettleSteps), findings, where, v.SettleSteps, s);
            v.DoubleSided = Bo(Row(DoubleSided), findings, where, v.DoubleSided, s);
            v.AvoidOthers = Bo(Row(AvoidOthers), findings, where, v.AvoidOthers, s);
            v.Shrink = Fl(Row(Shrink), findings, where, v.Shrink, s);
            v.ShrinkMovedOnly = Bo(Row(ShrinkMovedOnly), findings, where, v.ShrinkMovedOnly, s);
            v.ShrinkMoved = Fl(Row(ShrinkMoved), findings, where, v.ShrinkMoved, s);
            v.Compression = Fl(Row(Compression), findings, where, v.Compression, s);
            v.WeightReach = Fl(Row(WeightReach), findings, where, v.WeightReach, s);
            v.Tearable = Bo(Row(Tearable), findings, where, v.Tearable, s);
            v.TearLimit = Fl(Row(TearLimit), findings, where, v.TearLimit, s);
            v.TearOpen = Fl(Row(TearOpen), findings, where, v.TearOpen, s);
            v.TearRuns = Bo(Row(TearRuns), findings, where, v.TearRuns, s);
            v.Damage = Fl(Row(Damage), findings, where, v.Damage, s);
            return v;
        }

        /// <summary>
        /// (7.3a) A garment renderer's tear look as it acts, from its look entry's values <paramref name="values"/> (null: the defaults): clamped into their limits, a member of
        /// another form not used, both reported (cloth.range) at <paramref name="where"/>; the seed by default the renderer's (<see cref="LookSeedOf"/>).
        /// </summary>
        public static ClothLookValues Look(ClothValueSet values, string partKey, string renderer, FindingList findings = null, string where = null)
        {
            var v = new ClothLookValues();
            v.Look = Bo(Row(LookOn), findings, where, v.Look, values);
            v.FrayWidth = Fl(Row(FrayWidth), findings, where, v.FrayWidth, values);
            v.Threads = Fl(Row(Threads), findings, where, v.Threads, values);
            v.ThreadPitch = Fl(Row(ThreadPitch), findings, where, v.ThreadPitch, values);
            v.ThreadLength = Fl(Row(ThreadLength), findings, where, v.ThreadLength, values);
            v.Ragged = Fl(Row(Ragged), findings, where, v.Ragged, values);
            v.RaggedSize = Fl(Row(RaggedSize), findings, where, v.RaggedSize, values);
            v.EdgeTint = Fl(Row(EdgeTint), findings, where, v.EdgeTint, values);
            v.EdgeBand = Fl(Row(EdgeBand), findings, where, v.EdgeBand, values);
            v.FrayHems = Bo(Row(FrayHems), findings, where, v.FrayHems, values);
            v.Seed = In(Row(LookSeed), findings, where, LookSeedOf(partKey, renderer), values);
            return v;
        }

        /// <summary>(7.4) A chain part's values as they act (clamped; another form not used; reported as <see cref="Part"/> does). 7.1's chainBend, chainReach and
        /// chainRadius are no values: kept in the set, not applied, not reported (their legacy fields stay at 7.1's defaults).</summary>
        public static ClothChainValues Chain(ClothValueSet values, FindingList findings = null, string where = null)
        {
            var v = new ClothChainValues();
            ClothValueRow R(string name) => Row(name, ClothValueScope.Chain);
            v.Shape = Fl(R(Shape), findings, where, v.Shape, values);
            v.Angle = Fl(R(Angle), findings, where, v.Angle, values);
            v.Damping = Fl(R(Damping), findings, where, v.Damping, values);
            v.Inertia = Fl(R(Inertia), findings, where, v.Inertia, values);
            v.Gravity = Fl(R(Gravity), findings, where, v.Gravity, values);
            v.Sag = Fl(R(Sag), findings, where, v.Sag, values);
            v.Radius = Fl(R(Radius), findings, where, v.Radius, values);
            v.Lateral = Fl(R(Lateral), findings, where, v.Lateral, values);
            v.LateralBand = Fl(R(LateralBand), findings, where, v.LateralBand, values);
            v.LateralReach = Fl(R(LateralReach), findings, where, v.LateralReach, values);
            v.WindResponse = Fl(R(WindResponse), findings, where, v.WindResponse, values);
            v.MaxSpeed = Fl(R(MaxSpeed), findings, where, v.MaxSpeed, values);
            v.CollideBody = Bo(R(CollideBody), findings, where, v.CollideBody, values);
            v.CollideClothes = Bo(R(CollideClothes), findings, where, v.CollideClothes, values);
            return v;
        }

        /// <summary>(7.4) The chain values of <paramref name="values"/> taken back to their defaults (the panel's «Reset values»): every member of the chain table leaves,
        /// other members (7.1's three among them) stay. <paramref name="changed"/> says whether the set changed.</summary>
        public static void ResetChain(ClothValueSet values, out bool changed)
        {
            changed = false;
            if (values == null) throw new ArgumentNullException(nameof(values));
            var keep = values.Members.Where(m => Row(m.Key, ClothValueScope.Chain) == null).ToList();
            if (keep.Count == values.Members.Count) return;
            values.SetMembers(keep);
            changed = true;
        }

        // ---------- (7.4) the wind ----------

        /// <summary>(7.4) Wind value <paramref name="name"/> of <paramref name="w"/>'s wind as JSON (the defaults for a null block); null for no wind value.</summary>
        public static JToken GetWind(SceneClothWorld w, string name)
        {
            var d = w?.Wind ?? new SceneClothWind();
            switch (name)
            {
                case WindSpeed: return F(d.Speed);
                case WindYaw: return F(d.Yaw);
                case WindPitch: return F(d.Pitch);
                case WindGust: return F(d.Gust);
                case WindGustPeriod: return F(d.GustPeriod);
                case WindTurbulence: return F(d.Turbulence);
                case WindScale: return F(d.Scale);
                case WindSeed: return new JValue(d.Seed);
                case WindMap: return new JValue(d.Map);
                default: return null;
            }
        }

        /// <summary>(7.4) The wind's values as one JSON object, every member (the defaults included), in the order they are written.</summary>
        public static JObject WindObject(SceneClothWorld w)
        {
            var o = new JObject();
            foreach (var n in SceneClothWind.Names) o[n] = GetWind(w, n);
            return o;
        }

        /// <summary>
        /// (7.4) Sets every member of <paramref name="values"/> on <paramref name="w"/>'s wind, all or nothing (wind values only; JSON null takes a value back to its default;
        /// floats are held as their float32). What stops it (a text that names cloth.limit when a limit does), or null; nothing changes then. <paramref name="changed"/>
        /// says whether the wind changed.
        /// </summary>
        public static string SetWind(SceneClothWorld w, JObject values, out bool changed)
        {
            changed = false;
            if (w == null) throw new ArgumentNullException(nameof(w));
            if (values == null) return "values is an object";
            var c = (w.Wind ?? new SceneClothWind()).Clone();
            foreach (var p in values.Properties())
            {
                var r = Row(p.Name, ClothValueScope.Wind);
                if (r == null)
                {
                    var other = Row(p.Name);
                    return other == null ? "no value " + p.Name : p.Name + " is a value of " + ScopeText(other.Scope);
                }
                bool reset = p.Value == null || p.Value.Type == JTokenType.Null;
                if (!reset)
                {
                    string why = CheckRow(r, p.Name, p.Value);
                    if (why != null) return why;
                }
                float f = 0f;
                if (!reset && r.Type == ClothValueType.Float) TryFloat(p.Value, out f);
                if (f == 0f) f = 0f;   // -0 is held as 0 (written 0.0 either way)
                switch (p.Name)
                {
                    case WindSpeed: c.Speed = reset ? SceneClothWind.DefaultSpeed : f; break;
                    case WindYaw: c.Yaw = reset ? SceneClothWind.DefaultYaw : f; break;
                    case WindPitch: c.Pitch = reset ? SceneClothWind.DefaultPitch : f; break;
                    case WindGust: c.Gust = reset ? SceneClothWind.DefaultGust : f; break;
                    case WindGustPeriod: c.GustPeriod = reset ? SceneClothWind.DefaultGustPeriod : f; break;
                    case WindTurbulence: c.Turbulence = reset ? SceneClothWind.DefaultTurbulence : f; break;
                    case WindScale: c.Scale = reset ? SceneClothWind.DefaultScale : f; break;
                    case WindSeed:
                    {
                        int s = SceneClothWind.DefaultSeed;
                        if (!reset) TryInt(p.Value, out s);
                        c.Seed = s;
                        break;
                    }
                    default: c.Map = reset ? SceneClothWind.DefaultMap : p.Value.Value<bool>(); break;
                }
            }
            var was = w.Wind ?? new SceneClothWind();
            changed = !SameWind(was, c);
            w.Wind = c;
            return null;
        }

        static bool SameWind(SceneClothWind a, SceneClothWind b) =>
            a.Speed == b.Speed && a.Yaw == b.Yaw && a.Pitch == b.Pitch && a.Gust == b.Gust && a.GustPeriod == b.GustPeriod && a.Turbulence == b.Turbulence &&
            a.Scale == b.Scale && a.Seed == b.Seed && a.Map == b.Map && JToken.DeepEquals(a.Unknown == null ? null : WindUnknown(a), b.Unknown == null ? null : WindUnknown(b));

        static JObject WindUnknown(SceneClothWind d)
        {
            var o = new JObject();
            foreach (var m in d.Unknown.Members) o.Add(m.Key, m.Value.DeepClone());
            return o;
        }

        /// <summary>(7.4) The scene's wind as it acts (null: the defaults, off): each value clamped into its limits, what is changed reported to
        /// <paramref name="findings"/> (cloth.range) at <paramref name="where"/>.</summary>
        public static ClothWindValues Wind(SceneClothWorld w, FindingList findings = null, string where = null)
        {
            var v = new ClothWindValues();
            var d = w?.Wind;
            if (d == null) return v;
            string at = string.IsNullOrEmpty(where) ? SceneClothWind.MemberName : where + "." + SceneClothWind.MemberName;
            float Cl(string name, float value)
            {
                var r = Row(name, ClothValueScope.Wind);
                float c = Math.Min(r.Max, Math.Max(r.Min, value));
                if (c != value) Report(findings, at, name, name + " " + Lim(value) + " acts as " + Lim(c));
                return c;
            }
            v.Speed = Cl(WindSpeed, d.Speed);
            v.Yaw = Cl(WindYaw, d.Yaw);
            v.Pitch = Cl(WindPitch, d.Pitch);
            v.Gust = Cl(WindGust, d.Gust);
            v.GustPeriod = Cl(WindGustPeriod, d.GustPeriod);
            v.Turbulence = Cl(WindTurbulence, d.Turbulence);
            v.Scale = Cl(WindScale, d.Scale);
            v.Seed = Math.Min(MaxWindSeed, Math.Max(MinWindSeed, d.Seed));
            if (v.Seed != d.Seed) Report(findings, at, WindSeed, "seed " + d.Seed.ToString(CultureInfo.InvariantCulture) + " acts as " + v.Seed.ToString(CultureInfo.InvariantCulture));
            v.Map = d.Map;
            return v;
        }

        // ---------- scene values ----------

        /// <summary>Scene value <paramref name="name"/> of <paramref name="w"/> as JSON (maxSubsteps: 4 x substeps while absent); null for no scene value.</summary>
        public static JToken Get(SceneClothWorld w, string name)
        {
            w = w ?? new SceneClothWorld();
            switch (name)
            {
                case Voxel: return F(w.Voxel);
                case SkinOffset: return F(w.SkinOffset);
                case Substeps: return new JValue(w.Substeps);
                case MaxSubsteps: return new JValue(w.MaxSubsteps ?? 4 * w.Substeps);
                case Floor: return w.Floor == null ? null : new JValue(w.Floor);
                case Others: return new JValue(w.Others);
                case JumpDistance: return F(w.JumpDistance);
                case ResettleAuto: return new JValue(w.ResettleAuto);
                default: return null;
            }
        }

        /// <summary>Sets scene value <paramref name="name"/> on <paramref name="w"/> (JSON null: back to its default); the rules between two values are checked on the result. What
        /// stops it (a text that names cloth.limit when a limit does), or null; nothing changes then.</summary>
        public static string Set(SceneClothWorld w, string name, JToken value, out bool changed) =>
            SetMany(w, new JObject { [name] = value ?? JValue.CreateNull() }, out changed);

        /// <summary>Sets every member of <paramref name="values"/> on <paramref name="w"/>, all or nothing (scene values only).</summary>
        public static string SetMany(SceneClothWorld w, JObject values, out bool changed)
        {
            changed = false;
            if (w == null) throw new ArgumentNullException(nameof(w));
            if (values == null) return "values is an object";
            var c = w.Clone();
            foreach (var p in values.Properties())
            {
                var r = Row(p.Name);
                if (r == null) return "no value " + p.Name;
                if (r.Scope != ClothValueScope.Scene) return p.Name + " is a value of " + ScopeText(r.Scope);
                bool reset = p.Value == null || p.Value.Type == JTokenType.Null;
                if (!reset)
                {
                    string why = Check(p.Name, p.Value);
                    if (why != null) return why;
                }
                switch (p.Name)
                {
                    case Voxel: c.Voxel = reset ? SceneClothWorld.DefaultVoxel : (float)p.Value.Value<double>(); break;
                    case SkinOffset: c.SkinOffset = reset ? SceneClothWorld.DefaultSkinOffset : (float)p.Value.Value<double>(); break;
                    case Substeps: c.Substeps = reset ? SceneClothWorld.DefaultSubsteps : (int)p.Value.Value<double>(); break;
                    case MaxSubsteps: c.MaxSubsteps = reset ? (int?)null : (int)p.Value.Value<double>(); break;
                    case Floor: c.Floor = reset ? SceneClothWorld.FloorMap : p.Value.Value<string>(); break;
                    case Others: c.Others = reset ? SceneClothWorld.DefaultOthers : p.Value.Value<bool>(); break;
                    case ResettleAuto: c.ResettleAuto = reset ? SceneClothWorld.DefaultResettleAuto : p.Value.Value<bool>(); break;
                    default: c.JumpDistance = reset ? SceneClothWorld.DefaultJumpDistance : (float)p.Value.Value<double>(); break;
                }
            }
            if (c.MaxSubsteps.HasValue && c.MaxSubsteps.Value == 4 * c.Substeps) c.MaxSubsteps = null;
            string cross = CrossProblem(c);
            if (cross != null) return cross;
            changed = c.ToJson() != w.ToJson();
            w.Voxel = c.Voxel;
            w.SkinOffset = c.SkinOffset;
            w.Substeps = c.Substeps;
            w.MaxSubsteps = c.MaxSubsteps;
            w.Floor = c.Floor;
            w.Others = c.Others;
            w.JumpDistance = c.JumpDistance;
            w.ResettleAuto = c.ResettleAuto;
            return null;
        }

        /// <summary>The scene's values as they act (null: the defaults): clamped into their limits, the voxel to the nearer of its two, the skin offset at least twice the voxel's
        /// error, maxSubsteps 4 x substeps while absent and within substeps to 4 x substeps; what is changed is reported to <paramref name="findings"/> (cloth.range).</summary>
        public static ClothSceneValues Scene(SceneClothWorld w, FindingList findings = null, string where = null)
        {
            var v = new ClothSceneValues();
            if (w == null) { v.MaxSubsteps = 4 * v.Substeps; return v; }
            v.Voxel = w.Voxel == VoxelFine || w.Voxel == SceneClothWorld.DefaultVoxel ? w.Voxel : (Math.Abs(w.Voxel - VoxelFine) < Math.Abs(w.Voxel - SceneClothWorld.DefaultVoxel) ? VoxelFine : SceneClothWorld.DefaultVoxel);
            if (v.Voxel != w.Voxel) Report(findings, where, Voxel, "voxel " + Lim(w.Voxel) + " acts as " + Lim(v.Voxel));
            float lo = SkinOffsetFloor(v.Voxel);
            v.SkinOffset = Math.Min(MaxSkinOffset, Math.Max(lo, w.SkinOffset));
            if (v.SkinOffset != w.SkinOffset) Report(findings, where, SkinOffset, "skinOffset " + Lim(w.SkinOffset) + " acts as " + Lim(v.SkinOffset));
            v.Substeps = Math.Min(16, Math.Max(4, w.Substeps));
            if (v.Substeps != w.Substeps) Report(findings, where, Substeps, "substeps " + w.Substeps.ToString(CultureInfo.InvariantCulture) + " acts as " + v.Substeps.ToString(CultureInfo.InvariantCulture));
            int ms = w.MaxSubsteps ?? 4 * v.Substeps;
            v.MaxSubsteps = Math.Min(4 * v.Substeps, Math.Max(v.Substeps, ms));
            if (v.MaxSubsteps != ms) Report(findings, where, MaxSubsteps, "maxSubsteps " + ms.ToString(CultureInfo.InvariantCulture) + " acts as " + v.MaxSubsteps.ToString(CultureInfo.InvariantCulture));
            v.Floor = w.AppliedFloor;
            v.Others = w.Others;
            v.JumpDistance = Math.Min(5f, Math.Max(0.05f, w.JumpDistance));
            if (v.JumpDistance != w.JumpDistance) Report(findings, where, JumpDistance, "jumpDistance " + Lim(w.JumpDistance) + " acts as " + Lim(v.JumpDistance));
            v.ResettleAuto = w.ResettleAuto;
            return v;
        }

        /// <summary>The app setting cloth.settleFrameMs as it acts (5 to 200; a value of no number: 25).</summary>
        public static int SettleFrameMs(double? setting) =>
            setting.HasValue && !double.IsNaN(setting.Value) ? (int)Math.Round(Math.Min(SettleFrameMsMax, Math.Max(SettleFrameMsMin, setting.Value))) : SettleFrameMsDefault;
    }
}
