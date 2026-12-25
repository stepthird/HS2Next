// The history labels of StudioOps, one table used by the UI and the bridge handlers.
// Unity-free: package P mirrors these constants for the mono schema check, so the values here are the
// contract: the labels of the FK / IK / pose operations and the item labels
// (the item.set default per first path). The constraint, stain, ragdoll and cloth labels
// alias the edit commands' constants (Scene/Commands), so each of those strings has one definition; the mirror check
// resolves an alias from the command's source.
namespace HS2Next.Scenes.Runtime
{
    public sealed partial class StudioOps
    {
        /// <summary>History labels.</summary>
        public static class Labels
        {
            // tree
            public const string AddCharacter = "Add character";
            public const string AddItem = "Add item";
            public const string AddLight = "Add light";
            public const string AddFolder = "Add folder";
            public const string AddCamera = "Add camera";
            public const string Delete = "Delete";
            public const string Duplicate = "Duplicate";
            public const string Parent = "Parent";
            public const string Reorder = "Reorder";
            public const string Visibility = "Visibility";
            public const string Rename = "Rename";
            public const string CopyTransform = "Copy transform";
            // transform
            public const string Transform = "Transform";
            public const string ResetTransform = "Reset transform";
            public const string MoveToPivot = "Move to pivot";
            // chara
            public const string Animation = "Animation";
            public const string AnimationSpeed = "Animation speed";
            public const string AnimationOptions = "Animation options";
            public const string Face = "Face";
            public const string Hands = "Hands";
            public const string Look = "Look";
            public const string LookTarget = "Look target";
            public const string Clothes = "Clothes";
            public const string Accessories = "Accessories";
            public const string CharacterState = "Character state";
            public const string JointCorrection = "Joint correction";
            public const string ChangeCharacter = "Change character";
            public const string UseCardState = "Use card state";
            // FK / IK / pose
            public const string Fk = "FK";
            public const string FkBones = "FK bones";
            public const string FkFromAnimation = "FK from animation";
            public const string FkFromPose = "FK from pose";
            public const string Ik = "IK";
            public const string IkTargets = "IK targets";
            public const string IkFromAnimation = "IK from animation";
            public const string IkFromPose = "IK from pose";
            public const string ConvertIk = "Convert IK";
            public const string BakeIk = "Bake IK";
            public const string LoadPose = "Load pose";
            // item (item.set's default by the first path)
            public const string Item = "Item";
            public const string ItemColour = "Item colour";
            public const string ItemPattern = "Item pattern";
            public const string ItemAlpha = "Item alpha";
            public const string ItemEmission = "Item emission";
            public const string ItemPanel = "Item panel";
            public const string ItemFk = "Item FK";
            public const string ItemDynamicBones = "Item dynamic bones";
            public const string ItemOptions = "Item options";
            public const string ItemAnimation = "Item animation";
            // light / camera
            public const string Light = "Light";
            public const string CharaLight = "Chara light";
            public const string CameraSlot = "Camera slot";
            public const string ActiveCamera = "Active camera";
            public const string ReleaseCamera = "Release camera";
            public const string Camera = "Camera";
            // scene
            public const string Map = "Map";
            public const string MapPose = "Map pose";
            public const string MapOptions = "Map options";
            public const string MapLights = "Map lights";
            public const string Effects = "Effects";
            public const string ResetEffects = "Reset effects";
            public const string Sky = "Sky";
            public const string Sound = "Sound";
            public const string Title = "Title";
            // scene images (Phase 3.6 package C)
            public const string Background = "Background";
            public const string Frame = "Frame";
            // routes (Phase 3.6 package R)
            public const string AddRoute = "Add route";
            public const string AddRoutePoint = "Add route point";
            public const string DeleteRoutePoint = "Delete route point";
            public const string Route = "Route";
            public const string RoutePoint = "Route point";
            // files
            public const string ImportScene = "Import scene";
            // Maker edits (Phase 4.0 package B; StudioOps.Maker)
            public const string EditFace = "Edit face";
            public const string EditBody = "Edit body";
            public const string EditHair = "Edit hair";
            public const string EditClothes = "Edit clothes";
            public const string EditAccessory = "Edit accessory";
            public const string RenameCharacter = "Rename character";
            public const string EditCharacter = "Edit character";
            public const string ChangeItem = "Change item";
            public const string FacePreset = "Face preset";
            public const string AddAccessory = "Add accessory";
            public const string RemoveAccessory = "Remove accessory";
            public const string ReorderAccessories = "Reorder accessories";
            public const string CopyAccessory = "Copy accessory";
            // Phase 4.1 package B: the per-row reset to the reference value (StudioOps.ResetAppearance)
            public const string ResetValue = "Reset value";
            // Phase 4.4 package B: a coordinate worn from a coordinate card or file (StudioOps.ApplyCoordinate, every mode)
            public const string LoadCoordinate = "Load coordinate";
            // Phase 4.5 package B: an accessory moved to another build slot (StudioOps.MoveAccessoryToSlot, bridge only)
            public const string MoveAccessory = "Move accessory";
            // Phase 4.6 package B: a character load with the five flags (StudioOps.LoadCharacter; all five = Change character's swap)
            public const string LoadCharacter = "Load character";
            // Phase 6.3 package C: advanced pose (StudioOps.AdvancedPose)
            public const string BoneCorrection = "Bone correction";
            public const string ClearBoneCorrections = "Clear bone corrections";
            public const string JiggleValues = "Jiggle values";
            public const string ClearJiggleValues = "Clear jiggle values";
            public const string BlendShapes = "Blend shapes";
            public const string ClearBlendShapes = "Clear blend shapes";
            // Phase 6.4 package C: material edits (StudioOps.Materials)
            public const string MaterialEdit = "Material edit";
            public const string MaterialReset = "Reset material edit";
            public const string MaterialClear = "Clear material edits";
            public const string MaterialTexture = "Material texture";
            public const string MaterialShader = "Material shader";
            public const string HairBoneAdjust = "Hair bone adjustment";
            // Phase 6.5 package C: constraints (StudioOps.Constraints)
            public const string ConstraintAdd = ConstraintEditCommand.LabelAdd;
            public const string Constraint = ConstraintEditCommand.LabelEdit;
            public const string ConstraintRemove = ConstraintEditCommand.LabelRemove;
            public const string ConstraintClear = ConstraintEditCommand.LabelClear;
            public const string ConstraintReorder = ConstraintEditCommand.LabelReorder;
            public const string ConstraintTakeOffset = ConstraintEditCommand.LabelTakeOffset;
            // Phase 6.6 package C: stains (StudioOps.Wet)
            public const string WetAdd = WetEditCommand.LabelAdd;
            public const string WetRemove = WetEditCommand.LabelRemove;
            public const string WetEdit = WetEditCommand.LabelEdit;
            public const string WetKeep = WetEditCommand.LabelKeep;
            public const string WetStart = WetEditCommand.LabelStart;
            public const string WetDry = WetEditCommand.LabelDry;
            public const string WetClearPuddles = WetEditCommand.LabelClearPuddles;
            public const string WetFloor = WetEditCommand.LabelFloor;
            public const string WetOrigin = WetEditCommand.LabelOrigin;
            // Phase 6.7 package C: ragdolls (StudioOps.Ragdoll)
            public const string RagdollBuild = RagdollEditCommand.LabelRagdoll;
            public const string RagdollRelease = RagdollEditCommand.LabelRelease;
            public const string RagdollPin = RagdollEditCommand.LabelPin;
            public const string RagdollUnpin = RagdollEditCommand.LabelUnpin;
            public const string RagdollTie = RagdollEditCommand.LabelTie;
            public const string RagdollHold = RagdollEditCommand.LabelHold;
            public const string RagdollSettings = RagdollEditCommand.LabelSettings;
            public const string RagdollPusher = RagdollWorldEditCommand.LabelPusher;
            public const string RagdollObstacle = RagdollWorldEditCommand.LabelObstacle;
            public const string RagdollBake = RagdollEditCommand.LabelBake;
            public const string RagdollFollower = "Follower";
            // Phase 6.8 package C: bakes and cuts (StudioOps.Bake); Move marker is the Cutter tool's
            public const string BakeMake = "Bake to item";
            public const string BakeRename = "Rename bake";
            public const string CutMake = "Cut";
            public const string CutEdit = "Edit cut";
            public const string CutMoveMarker = "Move marker";
            // Phase 6.9 package C: scene scripts (StudioOps.Script, the script player; the strings of ScriptEditCommand)
            public const string ScriptAdd = "Add script";
            public const string ScriptEdit = "Edit script";
            public const string ScriptRemove = "Remove script";
            public const string ScriptCast = "Cast roles";
            public const string ScriptLoad = "Load script";
            public const string ScriptPrepare = "Prepare script";
            public const string ScriptCapture = "Save edits into script";
            public const string ScriptBorrow = "Borrow";
            // Phase 7.1 package C: cloth and hair physics (StudioOps.Cloth; the strings of ClothEditCommand)
            public const string Cloth = ClothEditCommand.LabelCloth;
            public const string ClothDrape = ClothEditCommand.LabelDrape;
            public const string HairPhysics = ClothEditCommand.LabelHair;
            // Phase 7.2 package C: the drape tools and the garment operations (StudioOps.Drape; a session's commit carries its mode's label). A pin stroke's
            // label is «Pin», the one of a ragdoll pin (labels are distinct): ClothPin names it.
            public const string ClothDrag = "Drag";
            public const string ClothFreeze = "Freeze";
            public const string ClothPush = "Push";
            public const string ClothSmooth = "Smooth";
            public const string ClothRestore = "Restore";
            public const string ClothButton = "Button";
            public const string ClothFlaps = "Inner flaps";
            public const string ClothWeights = "Weights";
            public const string ClothMasks = "Body masks";
            public const string ClothDoubleSided = "Double-sided";
            /// <summary>The label of a pin or unpin stroke («Pin», the same text as <see cref="RagdollPin"/>).</summary>
            public static string ClothPin => RagdollPin;
            // Phase 7.3 package C: undressing, tearing and grabbing (StudioOps.Undress; a session's commit carries its operation's label). The cloth cut is «Cut cloth»,
            // distinct from 6.8's «Cut» of a bake (the lead's ruling Q1, 2026-11-11 03:22); the tool's mode keeps the word «Cut».
            public const string ClothSlide = "Slide";
            public const string ClothTakeOff = "Take off";
            public const string ClothTear = "Tear";
            public const string ClothCut = "Cut cloth";
            public const string ClothHole = "Hole";
            public const string ClothMend = "Mend tears";
            public const string ClothGrab = "Grab";
            public const string ClothRelease = "Release grab";
            public const string ClothFollow = "Grab follows";
            // 73f package Q: «Quick tear» (StudioOps.UndressQuickTear), the Drape panel's one-click tear look
            public const string ClothQuickTear = "Quick tear";
            // Phase 7.3a package C: the look of torn clothes (StudioOps.Undress): the «Tear look» section's values and presets, the «Weak spots» brush; small holes reuse
            // «Hole» and «Mend tears», a damage set «Quick tear»
            public const string ClothLook = "Tear look";
            public const string ClothWeakSpots = "Weak spots";
            // Phase 7.4 package C: hair physics (StudioOps.Hair): a paint stroke by its channel, the scene's wind, a neighbours edit; hair.use and hair.set keep «Hair physics»
            public const string HairPaintShape = "Paint hair stiffness";
            public const string HairPaintAngle = "Paint movable angle";
            public const string HairWind = "Wind";
            public const string HairNeighbours = "Hair neighbours";

            /// <summary>Every label above, for the schema check and UiOpsTest.</summary>
            public static readonly string[] All =
            {
                AddCharacter, AddItem, AddLight, AddFolder, AddCamera, Delete, Duplicate, Parent, Reorder, Visibility, Rename, CopyTransform,
                Transform, ResetTransform, MoveToPivot,
                Animation, AnimationSpeed, AnimationOptions, Face, Hands, Look, LookTarget, Clothes, Accessories, CharacterState,
                JointCorrection, ChangeCharacter, UseCardState,
                Fk, FkBones, FkFromAnimation, FkFromPose, Ik, IkTargets, IkFromAnimation, IkFromPose, ConvertIk, BakeIk, LoadPose,
                Item, ItemColour, ItemPattern, ItemAlpha, ItemEmission, ItemPanel, ItemFk, ItemDynamicBones, ItemOptions, ItemAnimation,
                Light, CharaLight, CameraSlot, ActiveCamera, ReleaseCamera, Camera,
                Map, MapPose, MapOptions, MapLights, Effects, ResetEffects, Sky, Sound, Title,
                Background, Frame,
                AddRoute, AddRoutePoint, DeleteRoutePoint, Route, RoutePoint,
                ImportScene,
                EditFace, EditBody, EditHair, EditClothes, EditAccessory, RenameCharacter, EditCharacter, ChangeItem, FacePreset,
                AddAccessory, RemoveAccessory, ReorderAccessories, CopyAccessory,
                ResetValue, LoadCoordinate, MoveAccessory, LoadCharacter,
                BoneCorrection, ClearBoneCorrections, JiggleValues, ClearJiggleValues, BlendShapes, ClearBlendShapes,
                MaterialEdit, MaterialReset, MaterialClear, MaterialTexture, MaterialShader, HairBoneAdjust,
                ConstraintAdd, Constraint, ConstraintRemove, ConstraintClear, ConstraintReorder, ConstraintTakeOffset,
                WetAdd, WetRemove, WetEdit, WetKeep, WetStart, WetDry, WetClearPuddles, WetFloor, WetOrigin,
                RagdollBuild, RagdollRelease, RagdollPin, RagdollUnpin, RagdollTie, RagdollHold, RagdollSettings, RagdollPusher, RagdollObstacle, RagdollBake, RagdollFollower,
                BakeMake, BakeRename, CutMake, CutEdit, CutMoveMarker,
                ScriptAdd, ScriptEdit, ScriptRemove, ScriptCast, ScriptLoad, ScriptPrepare, ScriptCapture, ScriptBorrow,
                Cloth, ClothDrape, HairPhysics,
                ClothDrag, ClothFreeze, ClothPush, ClothSmooth, ClothRestore, ClothButton, ClothFlaps, ClothWeights, ClothMasks, ClothDoubleSided,
                ClothSlide, ClothTakeOff, ClothTear, ClothCut, ClothHole, ClothMend, ClothGrab, ClothRelease, ClothFollow,
                ClothQuickTear,
                ClothLook, ClothWeakSpots,
                HairPaintShape, HairPaintAngle, HairWind, HairNeighbours,
            };

            /// <summary>The label of a Maker edit by its area (MakerEdits.AreaOf / AppearancePaths.Area).</summary>
            public static string ForAppearanceArea(string area)
            {
                switch (area)
                {
                    case "face": return EditFace;
                    case "body": return EditBody;
                    case "hair": return EditHair;
                    case "clothes": return EditClothes;
                    case "accessory": return EditAccessory;
                    case "name": return RenameCharacter;
                    default: return EditCharacter;
                }
            }

            /// <summary>item.set's default label by the first item-section path (relative to `item.`).</summary>
            public static string ForItemPath(string rel)
            {
                if (rel == null) return Item;
                if (rel.StartsWith("colors", System.StringComparison.Ordinal)) return rel.Contains(".pattern") ? ItemPattern : ItemColour;
                if (rel.StartsWith("alpha", System.StringComparison.Ordinal)) return ItemAlpha;
                if (rel.StartsWith("emission", System.StringComparison.Ordinal) || rel.StartsWith("lightCancel", System.StringComparison.Ordinal)) return ItemEmission;
                if (rel.StartsWith("panel", System.StringComparison.Ordinal)) return ItemPanel;
                if (rel.StartsWith("fk", System.StringComparison.Ordinal)) return ItemFk;
                if (rel.StartsWith("dynamicBones", System.StringComparison.Ordinal)) return ItemDynamicBones;
                if (rel.StartsWith("options", System.StringComparison.Ordinal)) return ItemOptions;
                if (rel.StartsWith("anime", System.StringComparison.Ordinal)) return ItemAnimation;
                return Item;
            }
        }
    }
}
