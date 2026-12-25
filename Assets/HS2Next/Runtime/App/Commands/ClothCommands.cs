// The commands of cloth and hair physics (groups "cloth" and "hair", owner core, Since 1.4.0, experimental): a worn part as cloth on its character, its drape, pins, grabs,
// seams and values, the body field, items as obstacles, the store of garment definitions, and (7.4) a part's dynamic-bone chains under hair
// physics: its values, paint and neighbours, the A/B switch against the game's swing, its state, and the scene's wind.
//   cloth.parts, .use, .status, .set, .settle, .reset, .pin, .unpin, .grab, .release, .seam, .bake, .obstacle, .def.save, .def.list, .def.delete;
//   hair.use, .status, .set (7.1, widened in 7.4), hair.wind, .paint, .neighbors, .compare, .state (7.4)
// `key` names a character (an item for cloth.obstacle), `part` a part key as the material commands take it (clothes:<kind or 0..7>, hair:<part or 0..3>, acc:<id>), `renderer`
// one worn renderer of the part (absent: every worn renderer of the part). `id` stays the envelope's: a grab is `grab`, a store row `no`. What lasts goes through StudioOps (one
// history entry each, `undo: false` and a client's batch as every property command), so a timed command leaves the history alone; a settle makes its one entry when it ends.
// Over a limit a command answers bad_args with the word cloth.limit in the text. Every command works without a graphics device.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HS2Next.Api.Bridge;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HS2Next.App.Commands
{
    public static class ClothCommands
    {
        /// <summary>The commands of this file (CoreCommands.Phase71Names), in the order of the spec's table.</summary>
        public static readonly string[] Names =
        {
            "cloth.parts", "cloth.use", "cloth.status", "cloth.set", "cloth.settle", "cloth.reset", "cloth.pin", "cloth.unpin", "cloth.grab", "cloth.release", "cloth.seam",
            "cloth.bake", "cloth.obstacle", "cloth.def.save", "cloth.def.list", "cloth.def.delete", "hair.use", "hair.status", "hair.set",
            "hair.wind", "hair.paint", "hair.neighbors", "hair.compare", "hair.state",
        };

        /// <summary>CommandSpec.Since of these commands (the Api's version).</summary>
        public const string Since71 = "1.4.0";
        /// <summary>The help group of cloth.*.</summary>
        public const string GroupName = "cloth";
        /// <summary>The help group of hair.*.</summary>
        public const string HairGroupName = "hair";
        /// <summary>The timeout of cloth.settle and cloth.bake, seconds.</summary>
        public const double SettleTimeoutSec = 180;

        const string KeyDoc = "a built character";
        const string PartDoc = "clothes:<kind or 0..7>, hair:<part or 0..3> or acc:<id>";
        const string RendererDoc = "one worn renderer of the part; absent: every worn renderer";
        const string PointDoc = "[x, y, z] or {key, bone, offset}";
        const string ConstraintsDoc = "{stretch, bend, longRange, seams, islands}: how many of each";
        const string StatusRowDoc = "{key, part, renderer, mode, particles, constraints, broken, grabs, settled, settling, lastSettle, field, layer, missing, findings}: mode still or live; " +
            "constraints " + ConstraintsDoc + " or null with no instance; broken the seams broken now; grabs how many; settled true when the last settle came to rest; settling true while one runs; " +
            "lastSettle {steps, settled, ms, maxMove} or null; field {state, voxel, ms, bytes} of the character's body field, state none, baking or ready; layer as it acts or null; " +
            "missing true when the character no longer wears that garment (the entry rests and is kept); findings texts";
        const string ChainRowDoc = "{key, part, chains, particles, active}: active false while an FK group switches the chains off";
        const string SharedRowDoc = "{key, part, renderer, bones}: a renderer weighted to bones of the chains a cloth part holds still (they stop swinging while the part is cloth), " +
            "other than the cloth's own renderers; bones the names of those bones";
        const string NeighboursDoc = "{rule, pairs}: rule ring, bundle, definition (a saved or edited set) or none; pairs the neighbouring strands as [a, b] names";
        const string FindingsDoc = "texts \"id\" or \"id: detail\": hair.noNeighbours, hair.degenerate: points, hair.tree: branching bones, hair.updateMode: chains, hair.sharedBones, " +
            "hair.paintMismatch: roots, hair.fieldPending, hair.surfaceSkipped: renderers, hair.shaderHoles: renderers, hair.missing";
        const string HairRowDoc = "{key, part, ref, chains, particles, active, missing, body, garments, insideGarment, neighbours, lastCarry, carries, values, findings}: " +
            "active false while the chains are switched off or the game's swing is shown; missing true when the character no longer wears that part (the entry rests and is kept); " +
            "body field, fitted, pending or off; garments the garments the chains meet now; insideGarment the points left inside a garment; neighbours " + NeighboursDoc + " or null; " +
            "lastCarry {move, turn, time} of the last sudden move carried whole, or null; carries how many since the chains were taken; values every value as it acts; findings " + FindingsDoc;
        const string WindDoc = "{speed, yaw, pitch, gust, gustPeriod, turbulence, scale, seed, map}";
        const string HairValuesDoc = "shape (0-4), angle (0-2), damping (0-4), inertia (0-2), gravity (0-3), sag (0-1), radius (0-4), lateral (0-1), lateralBand (0-0.5), " +
            "lateralReach (1-4), windResponse (0-100), maxSpeed (0-200, 0 none), collideBody, collideClothes";

        static CommandSpec Spec(string name, string summary, CommandFlags flags) =>
            CommandKit.Spec(name, summary, GroupName).WithSince(Since71).WithFlags(flags | CommandFlags.Experimental);

        static CommandSpec HairSpec(string name, string summary, CommandFlags flags) =>
            CommandKit.Spec(name, summary, HairGroupName).WithSince(Since71).WithFlags(flags | CommandFlags.Experimental);

        /// <summary>Registers cloth.* (group cloth).</summary>
        public static void Register(ICommandRegistry r, AppCore app)
        {
            CommandKit.Register(r, app, Spec("cloth.parts", "The worn parts of a built character that can be cloth: one row per skinned renderer, with what the garment's key holds, whether its mesh can be read, the part's dynamic-bone chains and the cloth instance, if any.", CommandFlags.ReadOnly)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Return("parts", ArgTypes.ArrayOf(ArgTypes.Object), "{part, renderer, ref, category, vertices, readable, chains, instance}: renderer null for a part with chains and no skinned renderer; instance null or {mode, particles}")
                    .Example("{\"cmd\":\"cloth.parts\",\"key\":\"<id>\"}"),
                Parts);
            CommandKit.Register(r, app, Spec("cloth.use", "Makes a worn part cloth or takes it back; one history entry. The part's dynamic-bone chains under its bones stop while it is cloth. A garment whose definition is in the store takes it. With settle, a settle starts; read cloth.status for its end.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("on", ArgTypes.Bool, "false takes the part back to its skinned mesh and its chains", false, true)
                    .Arg("mode", ArgTypes.Enum(ClothPartEntry.ModeStill, ClothPartEntry.ModeLive), "still: drape and keep; live: solved every frame", false, ClothPartEntry.ModeStill)
                    .Arg("settle", ArgTypes.Bool, "starts a settle at once, as cloth.settle with wait false", false, false)
                    .Return("instances", ArgTypes.ArrayOf(ArgTypes.Object), "{part, renderer, particles, constraints, def}: constraints " + ConstraintsDoc + " or null when no instance was built; def store, scene or default")
                    .Example("{\"cmd\":\"cloth.use\",\"key\":\"<id>\",\"part\":\"clothes:top\"}"),
                Use);
            CommandKit.Register(r, app, Spec("cloth.status", "How the cloth of a character stands, or with no key of every character that has cloth or chains under hair physics.", CommandFlags.ReadOnly)
                    .Arg("key", ArgTypes.Node, "a character; absent: every character with cloth")
                    .Arg("part", ArgTypes.String, "one part; absent: every part")
                    .Return("burst", ArgTypes.Bool, "true when the solver runs as compiled code")
                    .Return("rows", ArgTypes.ArrayOf(ArgTypes.Object), StatusRowDoc)
                    .Return("chains", ArgTypes.ArrayOf(ArgTypes.Object), ChainRowDoc)
                    .Return("sharedChainBones", ArgTypes.ArrayOf(ArgTypes.Object), SharedRowDoc)
                    .Example("{\"cmd\":\"cloth.status\",\"key\":\"<id>\"}"),
                Status);
            CommandKit.Register(r, app, Spec("cloth.set", "Sets values in one history entry: a part's maxDistance, stretchLimit, seamWeld, innerFaces, islandAttach, stretchCompliance, bendCompliance, grabCompliance, seamCompliance, damping, friction [static, kinetic], thickness, selfCollision (off by default; on, or auto: on in settles only), layer, layerGap, gravityScale, settleSteps; the scene's voxel, skinOffset, substeps, maxSubsteps, floor (map, feet, none), others, jumpDistance. A value at its default leaves the file, null takes it back to its default; all or nothing. Values dragged merge into one entry.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, "a character; needed for the part's values")
                    .Arg("part", ArgTypes.String, "one part; absent: every cloth part of the character")
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("values", ArgTypes.Object, "name: value", true)
                    .Arg("scope", ArgTypes.Enum(StudioOps.ClothScopePart, StudioOps.ClothScopeScene), "part: the part's values; scene: the scene's", false, StudioOps.ClothScopePart)
                    .Return("changed", ArgTypes.ArrayOf(ArgTypes.String), "the names given that changed something")
                    .Example("{\"cmd\":\"cloth.set\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"values\":{\"maxDistance\":0.8}}"),
                Set);
            CommandKit.Register(r, app, Spec("cloth.settle", "Lets still cloth come to rest on the body as it stands, over frames, whatever the scene clock does; at its end the shape becomes the drape in one history entry. A live instance is not settled.", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("parts", ArgTypes.ArrayOf(ArgTypes.String), "part keys; absent: every still instance of the character")
                    .Arg("steps", ArgTypes.Int, "the most steps, 1 to 4800; absent: each part's settleSteps")
                    .Arg("wait", ArgTypes.Bool, "answer at the end; false: answer at once and read cloth.status", false, true)
                    .Return("instances", ArgTypes.ArrayOf(ArgTypes.Object), "with wait: {part, renderer, steps, settled, ms, maxMove}: settled false when it stopped at the most steps", false)
                    .Return("started", ArgTypes.Int, "with wait false: how many instances settle", false)
                    .Example("{\"cmd\":\"cloth.settle\",\"key\":\"<id>\",\"parts\":[\"clothes:top\"]}")
                    .WithTimeout(SettleTimeoutSec),
                Settle);
            CommandKit.Register(r, app, Spec("cloth.reset", "Drops the drape of a part, so it hangs from its skinned shape again, and stops its settle; one history entry.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Return("reset", ArgTypes.Int, "how many instances were reset")
                    .Example("{\"cmd\":\"cloth.reset\",\"key\":\"<id>\",\"part\":\"clothes:top\"}"),
                Reset);
            CommandKit.Register(r, app, Spec("cloth.pin", "Pins the cloth near a point to the skin: the particles within radius of the one nearest to the point follow the body. One history entry; saved in the garment's definition.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("at", ArgTypes.Any, "the point: " + PointDoc, true)
                    .Arg("radius", ArgTypes.Float, "units, 0.005 to 1", true)
                    .Arg("renderer", ArgTypes.String, RendererDoc + " whose nearest particle lies within radius, else the nearest")
                    .Return("pinned", ArgTypes.Int, "the particles pinned there")
                    .Example("{\"cmd\":\"cloth.pin\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"at\":{\"key\":\"<id>\",\"bone\":\"cf_J_Spine03\"},\"radius\":0.1}"),
                Pin);
            CommandKit.Register(r, app, Spec("cloth.unpin", "Takes pins off: near a point, or with no point every pin of the part. One history entry.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("at", ArgTypes.Any, "the point: " + PointDoc + "; absent: every pin")
                    .Arg("radius", ArgTypes.Float, "units, 0.005 to 1, with at", false, StudioOps.ClothUnpinRadius)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Return("unpinned", ArgTypes.Int, "the particles unpinned")
                    .Example("{\"cmd\":\"cloth.unpin\",\"key\":\"<id>\",\"part\":\"clothes:top\"}"),
                Unpin);
            CommandKit.Register(r, app, Spec("cloth.grab", "Grabs the cloth at a point: the particle nearest to it, and those within radius less and less, follow a target until released. The target is a fixed point or a node or a bone of a character, followed as it moves. One history entry; saved.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("at", ArgTypes.Any, "where it is grabbed: " + PointDoc, true)
                    .Arg("to", ArgTypes.Any, "the target: [x, y, z] (world) or {key, bone, offset}, kept as given", true)
                    .Arg("radius", ArgTypes.Float, "units, 0.005 to 1", false, ClothGrab.DefaultRadius)
                    .Arg("compliance", ArgTypes.Float, "0 to 1; absent: the part's grabCompliance")
                    .Arg("renderer", ArgTypes.String, "one worn renderer of the part; absent: the one nearest to the point")
                    .Return("grab", ArgTypes.String, "the grab's name in its part (g1, g2, ...)")
                    .Example("{\"cmd\":\"cloth.grab\",\"key\":\"<id>\",\"part\":\"clothes:bottom\",\"at\":[0,8,1],\"to\":{\"key\":\"<id>\",\"bone\":\"cf_J_Hand_R\"}}"),
                Grab);
            CommandKit.Register(r, app, Spec("cloth.release", "Releases a grab, or every grab of a part or of the character. One history entry.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, "one part; absent: every part")
                    .Arg("grab", ArgTypes.String, "one grab; absent: every grab")
                    .Return("released", ArgTypes.Int, "how many grabs went")
                    .Example("{\"cmd\":\"cloth.release\",\"key\":\"<id>\"}"),
                Release);
            CommandKit.Register(r, app, Spec("cloth.seam", "Adds a seam or a button between two vertices of a garment, which breaks when stretched past its break ratio; removes one; or mends a broken one. One history entry; saved in the garment's definition.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("a", ArgTypes.Int, "a render vertex", true)
                    .Arg("b", ArgTypes.Int, "the other render vertex", true)
                    .Arg("break", ArgTypes.Float, "the stretch ratio it breaks at, above 1", false, ClothSeam.DefaultBreak)
                    .Arg("kind", ArgTypes.Enum(StudioOps.ClothSeamKindSeam, StudioOps.ClothSeamKindButton), "seam or button", false, StudioOps.ClothSeamKindSeam)
                    .Arg("op", ArgTypes.Enum(StudioOps.ClothSeamAdd, StudioOps.ClothSeamRemove, StudioOps.ClothSeamMend), "add, remove or mend", true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Return("seams", ArgTypes.Int, "the garment's seams after it")
                    .Return("broken", ArgTypes.Int, "how many of them are broken")
                    .Example("{\"cmd\":\"cloth.seam\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"a\":812,\"b\":1040,\"op\":\"add\"}"),
                Seam);
            CommandKit.Register(r, app, Spec("cloth.bake", "Bakes the body field a settle collides with, for the character's pose now, or answers the one cached for that pose. No history.", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("voxel", ArgTypes.Float, "0.05 or 0.035 units; absent: the scene's")
                    .Return("ms", ArgTypes.Float, "milliseconds the bake took")
                    .Return("nodes", ArgTypes.Int, "the field's grid nodes")
                    .Return("bytes", ArgTypes.Int, "its memory")
                    .Return("cached", ArgTypes.Bool, "true when the field for this pose was there already")
                    .Example("{\"cmd\":\"cloth.bake\",\"key\":\"<id>\"}")
                    .WithTimeout(SettleTimeoutSec),
                Bake);
            CommandKit.Register(r, app, Spec("cloth.obstacle", "An item takes part as an obstacle of every cloth of the scene, as the box of its bounds or as its own meshes, or stops; one history entry.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, "an item", true)
                    .Arg("on", ArgTypes.Bool, "false: it stops", true)
                    .Arg("shape", ArgTypes.Enum(ClothObstacle.ShapeBox, ClothObstacle.ShapeMesh), "box or mesh (a mesh that cannot be read acts as the box)", false, ClothObstacle.ShapeBox)
                    .Return("obstacles", ArgTypes.Int, "how many items take part now")
                    .Example("{\"cmd\":\"cloth.obstacle\",\"key\":\"<id>\",\"on\":true}"),
                Obstacle);
            CommandKit.Register(r, app, Spec("cloth.def.save", "Keeps a garment's definition (its pins, seams, layer and values) in the store of garments, as a new row. Every later cloth.use of the same garment takes the newest row. No history.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, "one worn renderer of the part; needed when it has several")
                    .Arg("name", ArgTypes.String, "the row's name; absent: the renderer's")
                    .Return("no", ArgTypes.Int, "the new row's number")
                    .Example("{\"cmd\":\"cloth.def.save\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"name\":\"top pinned\"}"),
                DefSave);
            CommandKit.Register(r, app, Spec("cloth.def.list", "The store's garment definitions.", CommandFlags.ReadOnly)
                    .Arg("ref", ArgTypes.String, "one item's ref; absent: every row")
                    .Return("rows", ArgTypes.ArrayOf(ArgTypes.Object), "{no, key, name, created}: key {category, ref, renderer, vertices}, created in UTC")
                    .Example("{\"cmd\":\"cloth.def.list\"}"),
                DefList);
            CommandKit.Register(r, app, Spec("cloth.def.delete", "Deletes a row of the store; its file goes when no row lists it. What scenes hold is never touched. No history.", CommandFlags.Mutates)
                    .Arg("no", ArgTypes.Int, "the row's number", true)
                    .Return("deleted", ArgTypes.Bool, "true")
                    .Example("{\"cmd\":\"cloth.def.delete\",\"no\":74100001}"),
                DefDelete);
        }

        /// <summary>Registers hair.* (group hair).</summary>
        public static void RegisterHair(ICommandRegistry r, AppCore app)
        {
            CommandKit.Register(r, app, HairSpec("hair.use", "Puts parts' dynamic-bone chains under hair physics, which keeps their swing, collides them with the body, the clothes and obstacles, holds neighbouring strands together and takes the scene's wind, or gives them back to the game's swing; one history entry for every part named. A part whose garment has a saved definition takes its neighbours.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc + "; or parts")
                    .Arg("parts", ArgTypes.ArrayOf(ArgTypes.String), "several part keys in one entry; or part")
                    .Arg("on", ArgTypes.Bool, "false gives them back to the game's swing", false, true)
                    .Return("chains", ArgTypes.Int, "the chains under hair physics now, of every part named")
                    .Return("particles", ArgTypes.Int, "their points")
                    .Return("neighbours", ArgTypes.Object, NeighboursDoc + "; of the one part named (null with several parts or off)")
                    .Return("findings", ArgTypes.ArrayOf(ArgTypes.String), FindingsDoc)
                    .Return("parts", ArgTypes.ArrayOf(ArgTypes.Object), "{part, chains, particles, neighbours, findings} per part, in the order given")
                    .Example("{\"cmd\":\"hair.use\",\"key\":\"<id>\",\"part\":\"hair:back\"}"),
                HairUse);
            CommandKit.Register(r, app, HairSpec("hair.status", "The chains under hair physics, of a character or of every character, and the scene's wind.", CommandFlags.ReadOnly)
                    .Arg("key", ArgTypes.Node, "a character; absent: every character")
                    .Arg("part", ArgTypes.String, "one part; absent: every part")
                    .Return("rows", ArgTypes.ArrayOf(ArgTypes.Object), HairRowDoc)
                    .Return("wind", ArgTypes.Object, WindDoc + ": the scene's wind as stored")
                    .Example("{\"cmd\":\"hair.status\"}"),
                HairStatus);
            CommandKit.Register(r, app, HairSpec("hair.set", "Sets a part's hair physics values in one history entry: " + HairValuesDoc + ". A value at its default leaves the file, null takes it back to its default; all or nothing.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("values", ArgTypes.Object, "name: value", true)
                    .Return("changed", ArgTypes.ArrayOf(ArgTypes.String), "the names given that changed something")
                    .Example("{\"cmd\":\"hair.set\",\"key\":\"<id>\",\"part\":\"hair:back\",\"values\":{\"shape\":1.5}}"),
                HairSet);
            CommandKit.Register(r, app, HairSpec("hair.wind", "Sets the scene's wind, off by default (speed 0), in one history entry «Wind»; with over the values change smoothly over that many seconds of scene time (a timed call leaves the history alone). A value null goes back to its default; all or nothing.", CommandFlags.Mutates)
                    .Arg("speed", ArgTypes.Float, "units per second, 0 to 200; 0 is no wind")
                    .Arg("yaw", ArgTypes.Float, "degrees about the world's up, -360 to 360; 0 blows toward +z, 90 (the default) toward +x")
                    .Arg("pitch", ArgTypes.Float, "degrees up and down, -90 to 90")
                    .Arg("gust", ArgTypes.Float, "gusts, 0 to 1")
                    .Arg("gustPeriod", ArgTypes.Float, "seconds between gusts, 0.5 to 20")
                    .Arg("turbulence", ArgTypes.Float, "turbulence, 0 to 1")
                    .Arg("scale", ArgTypes.Float, "the size of the turbulence's swirls, units, 1 to 50")
                    .Arg("seed", ArgTypes.Int, "the gusts' and swirls' pattern, 0 to 65535")
                    .Arg("map", ArgTypes.Bool, "true adds the map's wind zones")
                    .Arg("over", ArgTypes.Float, "seconds of scene time to reach the values, 0 to 60; the yaw turns the shorter way, seed and map change at once", false, 0f)
                    .Return("wind", ArgTypes.Object, WindDoc + ": the values the call sets")
                    .Example("{\"cmd\":\"hair.wind\",\"speed\":30,\"yaw\":90}"),
                HairWind);
            CommandKit.Register(r, app, HairSpec("hair.paint", "Paints the stiffness or the movable angle of a part's chain points within a radius of a point, in one history entry («Paint hair stiffness» or «Paint movable angle»); saved in the scene.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("at", ArgTypes.Any, "the brush's centre: " + PointDoc, true)
                    .Arg("radius", ArgTypes.Float, "units, 0.05 to 2", true)
                    .Arg("shape", ArgTypes.Float, "the stiffness in percent: set 0 to 400 (100 as unpainted), add -400 to 400; or angle")
                    .Arg("angle", ArgTypes.Float, "the movable angle in degrees: set 0 to 180, add -180 to 180; or shape")
                    .Arg("op", ArgTypes.Enum(StudioOps.HairPaintAdd, StudioOps.HairPaintSet, StudioOps.HairPaintErase), "add, set or erase (shape or angle names what is erased; its number is not read)", true)
                    .Return("painted", ArgTypes.Int, "the points within the radius")
                    .Example("{\"cmd\":\"hair.paint\",\"key\":\"<id>\",\"part\":\"hair:back\",\"at\":{\"key\":\"<id>\",\"bone\":\"cf_J_Head\"},\"radius\":0.5,\"shape\":150,\"op\":\"set\"}"),
                HairPaint);
            CommandKit.Register(r, app, HairSpec("hair.neighbors", "Lists the neighbouring strands a part's chains hold together, or adds or removes a pair, or goes back to the pairs found by the rule, in one history entry «Hair neighbours» (list makes none).", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("op", ArgTypes.Enum(StudioOps.HairNeighboursList, StudioOps.HairNeighboursAdd, StudioOps.HairNeighboursRemove, StudioOps.HairNeighboursReset), "list, add, remove or reset", true)
                    .Arg("a", ArgTypes.String, "a strand, <root bone>/<leaf bone> (a tip <root bone>/<last bone>#tip); with add and remove")
                    .Arg("b", ArgTypes.String, "the other strand; with add and remove")
                    .Return("rule", ArgTypes.String, "ring, bundle, definition or none")
                    .Return("pairs", ArgTypes.ArrayOf(ArgTypes.Any), "the neighbouring strands as [a, b] names")
                    .Return("rings", ArgTypes.ArrayOf(ArgTypes.Any), "the rings as lists of strand names")
                    .Example("{\"cmd\":\"hair.neighbors\",\"key\":\"<id>\",\"part\":\"hair:back\",\"op\":\"list\"}"),
                HairNeighbors);
            CommandKit.Register(r, app, HairSpec("hair.compare", "Shows a part's chains with the game's swing or with hair physics again, to compare; not saved and no history entry.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("show", ArgTypes.Enum(StudioOps.HairShowGame, StudioOps.HairShowPhysics), "game or physics", true)
                    .Return("show", ArgTypes.String, "what the part shows now")
                    .Example("{\"cmd\":\"hair.compare\",\"key\":\"<id>\",\"part\":\"hair:back\",\"show\":\"game\"}"),
                HairCompare);
            CommandKit.Register(r, app, HairSpec("hair.state", "The points of a part's chains under hair physics as last solved.", CommandFlags.ReadOnly)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Return("particles", ArgTypes.ArrayOf(ArgTypes.Any), "[x, y, z] world positions, the chains in the part's order, each root first, tips included")
                    .Return("asleep", ArgTypes.Bool, "true while the chains rest")
                    .Return("body", ArgTypes.String, "field, fitted, pending or off")
                    .Return("garments", ArgTypes.Int, "the garments the chains meet now")
                    .Return("insideGarment", ArgTypes.ArrayOf(ArgTypes.Int), "the indices of the points left inside a garment")
                    .Example("{\"cmd\":\"hair.state\",\"key\":\"<id>\",\"part\":\"hair:back\"}"),
                HairState);
        }

        // ------------------------------------------------------------ arguments

        static string Part(CoreContext c)
        {
            string p = CommandKit.OptString(c, "part");
            if (p == null) throw new BridgeException(BridgeError.Missing("part", ArgTypes.String));
            return p;
        }

        static JObject Values(CoreContext c)
        {
            if (CommandKit.Absent(c, "values")) throw new BridgeException(BridgeError.Missing("values", ArgTypes.Object));
            return AdvancedPoseCommands.JsonArg(c, "values");
        }

        static Vector3 At(CoreContext c, string arg)
        {
            var t = WetCommands.Raw(c, arg);
            if (t == null) throw new BridgeException(BridgeError.Missing(arg, ArgTypes.Any));
            return WetCommands.PointOf(c, arg, t, false);
        }

        // a grab's target as the block keeps it: [x, y, z] (world) or {key, bone, offset} (a node, or a bone of a character, and an offset in its space)
        static ClothPoint To(CoreContext c)
        {
            var t = WetCommands.Raw(c, "to");
            if (t == null) throw new BridgeException(BridgeError.Missing("to", ArgTypes.Any));
            if (t is JArray) return ClothPoint.World(AdvancedPoseCommands.JsonVec3(t, "to").Value);
            if (!(t is JObject o)) throw CommandKit.BadArgs("to", PointDoc);
            WetCommands.PointOf(c, "to", t, false, out var n);   // the node, the bone and the offset are checked where they stand now
            string bone = o["bone"] != null && o["bone"].Type == JTokenType.String ? (string)o["bone"] : "";
            return ClothPoint.Of(n.Id, bone, AdvancedPoseCommands.JsonVec3(o["offset"], "to.offset") ?? Vec3.Zero);
        }

        static string Kind(CoreContext c, string arg, string def, params string[] allowed)
        {
            string v = CommandKit.OptString(c, arg) ?? def;
            if (v != null && Array.IndexOf(allowed, v) < 0) throw CommandKit.BadArgs(arg, string.Join(", ", allowed));
            return v;
        }

        static object Constraints(ClothInstanceRow i) =>
            i == null ? null : new BridgeReply { ["stretch"] = i.Stretch, ["bend"] = i.Bend, ["longRange"] = i.LongRange, ["seams"] = i.Seams, ["islands"] = i.Islands };

        static object SettleRow(ClothSettleResult s) =>
            s == null ? null : new BridgeReply { ["steps"] = s.Steps, ["settled"] = s.Settled, ["ms"] = Math.Round(s.Ms, 1), ["maxMove"] = (double)s.MaxMove };

        static string Created(DateTime d) => d.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        // ------------------------------------------------------------ cloth.*

        static object Parts(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothParts(n.Id));
            var rows = new List<object>();
            foreach (var p in (List<ClothPartListRow>)r.Value)
                rows.Add(new BridgeReply
                {
                    ["part"] = p.Part, ["renderer"] = p.Renderer, ["ref"] = p.Ref, ["category"] = p.Category, ["vertices"] = p.Vertices, ["readable"] = p.Readable, ["chains"] = p.Chains,
                    ["instance"] = p.Instance == null ? null : new BridgeReply { ["mode"] = p.Instance.Mode, ["particles"] = p.Instance.Particles },
                });
            return new BridgeReply().With("parts", rows);
        }

        static object Use(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string mode = Kind(c, "mode", ClothPartEntry.ModeStill, ClothPartEntry.ModeStill, ClothPartEntry.ModeLive);
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothUse(n.Id, Part(c), CommandKit.OptString(c, "renderer"), CommandKit.OptBool(c, "on") ?? true, mode,
                CommandKit.OptBool(c, "settle") ?? false, CommandKit.Exec(c, StudioOps.Labels.Cloth)));
            var list = new List<object>();
            foreach (var u in (List<ClothUsedRow>)r.Value)
                list.Add(new BridgeReply { ["part"] = u.Part, ["renderer"] = u.Renderer, ["particles"] = u.Instance?.Particles ?? 0, ["constraints"] = Constraints(u.Instance), ["def"] = u.Def });
            return new BridgeReply().With("instances", list);
        }

        static object StatusRow(ClothStatusRow s)
        {
            var i = s.Instance;
            return new BridgeReply
            {
                ["key"] = s.Key, ["part"] = s.Part, ["renderer"] = s.Renderer, ["mode"] = s.Mode, ["particles"] = i?.Particles ?? 0, ["constraints"] = Constraints(i),
                ["broken"] = s.Broken, ["grabs"] = s.Grabs, ["settled"] = i != null && i.Settled, ["settling"] = i != null && i.Settling, ["lastSettle"] = SettleRow(i?.LastSettle),
                ["field"] = new BridgeReply { ["state"] = s.Field?.State ?? "none", ["voxel"] = (double)(s.Field?.Voxel ?? 0f), ["ms"] = Math.Round(s.Field?.Ms ?? 0, 1), ["bytes"] = s.Field?.Bytes ?? 0 },
                ["layer"] = i != null ? i.Layer : (int?)null, ["missing"] = s.Missing, ["findings"] = new List<string>(s.Findings),
            };
        }

        static object ChainRow(ClothChainStatusRow h) =>
            new BridgeReply { ["key"] = h.Key, ["part"] = h.Part, ["chains"] = h.Chains, ["particles"] = h.Particles, ["active"] = h.Active };

        // the characters of a status: the key, or every character whose block holds something
        static IEnumerable<TreeNode> Characters(CoreContext c, TreeNode key)
        {
            if (key != null) { yield return key; yield break; }
            foreach (var n in c.Session.Model.PreOrder())
                if (n.State is CharaNodeState st && !st.Cloth.IsEmpty) yield return n;
        }

        static object Status(CoreContext c)
        {
            var key = CommandKit.OptionalNode(c, "key");
            if (key != null) CommandKit.KeyKind.Chara.Check(key, "key");
            string part = CommandKit.OptString(c, "part");
            if (part != null && ClothPartKeys.Canonical(part) == null) throw CommandKit.BadArgs("part", "a part key", "no part \"" + part + "\": a part is " + ClothPartKeys.List());
            var ops = CommandKit.Ops(c);
            var rows = new List<object>();
            var chains = new List<object>();
            var shared = new List<object>();
            foreach (var n in Characters(c, key))
            {
                foreach (var s in ops.ClothStatus(n.Id, part) ?? new List<ClothStatusRow>()) rows.Add(StatusRow(s));
                foreach (var h in ops.ClothChainStatus(n.Id, part) ?? new List<ClothChainStatusRow>()) chains.Add(ChainRow(h));
                foreach (var b in ops.ClothSharedChainBones(n.Id, part) ?? new List<SharedChainBonesRow>())
                    shared.Add(new BridgeReply { ["key"] = b.Key, ["part"] = b.Part, ["renderer"] = b.Renderer, ["bones"] = new List<string>(b.Bones) });
            }
            return new BridgeReply().With("burst", ClothPart.BurstEnabled).With("rows", rows).With("chains", chains).With("sharedChainBones", shared);
        }

        static object Set(CoreContext c)
        {
            string scope = Kind(c, "scope", StudioOps.ClothScopePart, StudioOps.ClothScopePart, StudioOps.ClothScopeScene);
            var values = Values(c);
            var key = CommandKit.OptionalNode(c, "key");
            if (key != null) CommandKit.KeyKind.Chara.Check(key, "key");
            if (scope == StudioOps.ClothScopePart && key == null) throw new BridgeException(BridgeError.Missing("key", ArgTypes.Node));
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothSet(key?.Id, CommandKit.OptString(c, "part"), CommandKit.OptString(c, "renderer"), values, scope, CommandKit.Exec(c, StudioOps.Labels.Cloth)));
            return new BridgeReply().With("changed", new List<string>(r.Changed));
        }

        static object SettleReply(ClothRun run)
        {
            var list = new List<object>();
            foreach (var s in run.Results)
                list.Add(new BridgeReply { ["part"] = s.Key.Part, ["renderer"] = s.Key.Renderer, ["steps"] = s.Steps, ["settled"] = s.Settled, ["ms"] = Math.Round(s.Ms, 1), ["maxMove"] = (double)s.MaxMove });
            return new BridgeReply().With("instances", list);
        }

        static object Settle(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            var parts = CommandKit.OptStrings(c, "parts");
            int? steps = CommandKit.OptInt(c, "steps");
            bool wait = CommandKit.OptBool(c, "wait") ?? true;
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothSettle(n.Id, parts, steps, CommandKit.Exec(c, StudioOps.Labels.ClothDrape)));
            var run = (ClothRun)r.Value;
            if (!wait) return new BridgeReply().With("started", run.Done ? run.Results.Count : CommandKit.Ops(c).ClothStatus(n.Id).FindAll(s => s.Instance != null && s.Instance.Settling).Count);
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return SettleReply(run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x =>
            {
                try
                {
                    if (x.ErrorCode != null) d.Fail(new BridgeError(x.ErrorCode, x.Error));
                    else d.Complete(SettleReply(x));
                }
                catch (Exception e) { d.Fail(e); }
            });
            return null;
        }

        static object Reset(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothReset(n.Id, Part(c), CommandKit.OptString(c, "renderer"), CommandKit.Exec(c, StudioOps.Labels.Cloth)));
            return new BridgeReply().With("reset", r.Value is int k ? k : 0);
        }

        static object Pin(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var at = At(c, "at");
            float? radius = WetCommands.Number(c, "radius");
            if (radius == null) throw new BridgeException(BridgeError.Missing("radius", ArgTypes.Float));
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothPin(n.Id, part, at, radius.Value, CommandKit.OptString(c, "renderer"), CommandKit.Exec(c, StudioOps.Labels.Cloth)));
            return new BridgeReply().With("pinned", r.Value is int k ? k : 0);
        }

        static object Unpin(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            Vector3? at = CommandKit.Absent(c, "at") ? (Vector3?)null : At(c, "at");
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothUnpin(n.Id, part, at, WetCommands.Number(c, "radius"), CommandKit.OptString(c, "renderer"), CommandKit.Exec(c, StudioOps.Labels.Cloth)));
            return new BridgeReply().With("unpinned", r.Value is int k ? k : 0);
        }

        static object Grab(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var at = At(c, "at");
            var to = To(c);
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothAddGrab(n.Id, part, at, to, WetCommands.Number(c, "radius"), WetCommands.Number(c, "compliance"), CommandKit.OptString(c, "renderer"),
                CommandKit.Exec(c, StudioOps.Labels.Cloth)));
            return new BridgeReply().With("grab", r.Value as string);
        }

        static object Release(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothRelease(n.Id, CommandKit.OptString(c, "part"), CommandKit.OptString(c, "grab"), CommandKit.Exec(c, StudioOps.Labels.Cloth)));
            return new BridgeReply().With("released", r.Value is int k ? k : 0);
        }

        static object Seam(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            int? a = CommandKit.OptInt(c, "a"), b = CommandKit.OptInt(c, "b");
            if (a == null) throw new BridgeException(BridgeError.Missing("a", ArgTypes.Int));
            if (b == null) throw new BridgeException(BridgeError.Missing("b", ArgTypes.Int));
            string op = Kind(c, "op", null, StudioOps.ClothSeamAdd, StudioOps.ClothSeamRemove, StudioOps.ClothSeamMend);
            if (op == null) throw new BridgeException(BridgeError.Missing("op", ArgTypes.String));
            string kind = Kind(c, "kind", StudioOps.ClothSeamKindSeam, StudioOps.ClothSeamKindSeam, StudioOps.ClothSeamKindButton);
            float brk = WetCommands.Number(c, "break") ?? ClothSeam.DefaultBreak;
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothEditSeam(n.Id, part, a.Value, b.Value, op, brk, kind, CommandKit.OptString(c, "renderer"), CommandKit.Exec(c, StudioOps.Labels.Cloth)));
            var (seams, broken) = r.Value is ValueTuple<int, int> t ? t : (0, 0);
            return new BridgeReply().With("seams", seams).With("broken", broken);
        }

        static object BakeReply(ClothRun run)
        {
            var f = run.Field ?? new ClothFieldInfo();
            return new BridgeReply().With("ms", Math.Round(f.Ms, 1)).With("nodes", f.Nodes).With("bytes", f.Bytes).With("cached", run.Cached);
        }

        static object Bake(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothBake(n.Id, WetCommands.Number(c, "voxel")));
            var run = (ClothRun)r.Value;
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return BakeReply(run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x =>
            {
                try
                {
                    if (x.ErrorCode != null) d.Fail(new BridgeError(x.ErrorCode, x.Error));
                    else d.Complete(BakeReply(x));
                }
                catch (Exception e) { d.Fail(e); }
            });
            return null;
        }

        static object Obstacle(CoreContext c)
        {
            var n = CommandKit.KeyKind.Item.Check(CommandKit.Node(c, "key"), "key");
            bool? on = CommandKit.OptBool(c, "on");
            if (on == null) throw new BridgeException(BridgeError.Missing("on", ArgTypes.Bool));
            string shape = Kind(c, "shape", null, ClothObstacle.ShapeBox, ClothObstacle.ShapeMesh);
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothSetObstacle(n.Id, on.Value, shape, CommandKit.Exec(c, StudioOps.Labels.Cloth)));
            return new BridgeReply().With("obstacles", r.Value is int k ? k : CommandKit.Ops(c).ClothWorldBlock?.Obstacles.Count ?? 0);
        }

        static object DefSave(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var ops = CommandKit.Ops(c);
            // (7.4) a part whose chains are under hair physics: its neighbours as the garment's part-level definition (section 7)
            var r = CommandKit.Check(c, ops.HairDefSaveApplies(n.Id, part) ? ops.HairDefSave(n.Id, part, CommandKit.OptString(c, "name"))
                : ops.ClothDefSave(n.Id, part, CommandKit.OptString(c, "renderer"), CommandKit.OptString(c, "name")));
            return new BridgeReply().With("no", r.Value is int k ? k : 0);
        }

        static object DefList(CoreContext c)
        {
            var r = CommandKit.Check(c, CommandKit.Ops(c).ClothDefList(CommandKit.OptString(c, "ref")));
            var rows = new List<object>();
            foreach (var x in (List<ClothStoreRow>)r.Value)
                rows.Add(new BridgeReply
                {
                    ["no"] = x.No,
                    ["key"] = new BridgeReply { ["category"] = x.Key?.Category ?? 0, ["ref"] = x.Key?.Ref, ["renderer"] = x.Key?.Renderer, ["vertices"] = x.Key?.Vertices ?? 0 },
                    ["name"] = x.Name, ["created"] = Created(x.Created),
                });
            return new BridgeReply().With("rows", rows);
        }

        static object DefDelete(CoreContext c)
        {
            int? no = CommandKit.OptInt(c, "no");
            if (no == null) throw new BridgeException(BridgeError.Missing("no", ArgTypes.Int));
            CommandKit.Check(c, CommandKit.Ops(c).ClothDefDelete(no.Value));
            return new BridgeReply().With("deleted", true);
        }

        // ------------------------------------------------------------ hair.*

        static double D(float f) => double.Parse(f.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

        static object Neighbours(HairNeighboursRow n) =>
            n == null ? null : new BridgeReply { ["rule"] = n.Rule, ["pairs"] = n.Pairs.Select(p => new List<string>(p)).ToList() };

        static object UseRow(HairUseRow u) =>
            new BridgeReply
            {
                ["part"] = u.Part, ["chains"] = u.Instance?.Chains.Count ?? 0, ["particles"] = u.Instance?.Particles ?? 0,
                ["neighbours"] = Neighbours(StudioOps.HairNeighboursOf(u.Instance)), ["findings"] = StudioOps.HairFindings(u.Instance),
            };

        static object HairUse(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = CommandKit.OptString(c, "part");
            var parts = CommandKit.OptStrings(c, "parts");
            if (part != null && parts != null) throw CommandKit.BadArgs("parts", "part or parts", "give part or parts, not both");
            if (part == null && parts == null) throw new BridgeException(BridgeError.Missing("part", ArgTypes.String));
            if (parts != null && parts.Length == 0) throw CommandKit.BadArgs("parts", ArgTypes.ArrayOf(ArgTypes.String), "no part given");
            var r = CommandKit.Check(c, CommandKit.Ops(c).HairUse(n.Id, parts ?? new[] { part }, CommandKit.OptBool(c, "on") ?? true, CommandKit.Exec(c, StudioOps.Labels.HairPhysics),
                parts != null ? "parts" : "part"));
            var rows = r.Value as List<HairUseRow> ?? new List<HairUseRow>();
            var findings = new List<string>();
            foreach (var u in rows) findings.AddRange(StudioOps.HairFindings(u.Instance));
            return new BridgeReply()
                .With("chains", rows.Sum(u => u.Instance?.Chains.Count ?? 0))
                .With("particles", rows.Sum(u => u.Instance?.Particles ?? 0))
                .With("neighbours", rows.Count == 1 ? Neighbours(StudioOps.HairNeighboursOf(rows[0].Instance)) : null)
                .With("findings", findings)
                .With("parts", rows.Select(UseRow).ToList());
        }

        static object ValuesOf(ClothChainValues v)
        {
            v = v ?? new ClothChainValues();
            return new BridgeReply
            {
                [ClothValues.Shape] = D(v.Shape), [ClothValues.Angle] = D(v.Angle), [ClothValues.Damping] = D(v.Damping), [ClothValues.Inertia] = D(v.Inertia),
                [ClothValues.Gravity] = D(v.Gravity), [ClothValues.Sag] = D(v.Sag), [ClothValues.Radius] = D(v.Radius), [ClothValues.Lateral] = D(v.Lateral),
                [ClothValues.LateralBand] = D(v.LateralBand), [ClothValues.LateralReach] = D(v.LateralReach), [ClothValues.WindResponse] = D(v.WindResponse),
                [ClothValues.MaxSpeed] = D(v.MaxSpeed), [ClothValues.CollideBody] = v.CollideBody, [ClothValues.CollideClothes] = v.CollideClothes,
            };
        }

        static object HairRow(HairStatusRow h)
        {
            var i = h.Instance;
            var carry = i?.LastCarry;
            return new BridgeReply
            {
                ["key"] = h.Key, ["part"] = h.Part, ["ref"] = h.Ref, ["chains"] = i?.Chains.Count ?? 0, ["particles"] = i?.Particles ?? 0, ["active"] = i != null && i.Active,
                ["missing"] = h.Missing, ["body"] = h.Body, ["garments"] = h.Garments, ["insideGarment"] = i != null ? i.InsideGarmentParticles().Count : 0,
                ["neighbours"] = Neighbours(StudioOps.HairNeighboursOf(i)),
                ["lastCarry"] = carry == null ? null : new BridgeReply { ["move"] = D(carry.Value.Move), ["turn"] = D(carry.Value.Turn), ["time"] = carry.Value.Time },
                ["carries"] = i?.Carries ?? 0, ["values"] = ValuesOf(h.Values), ["findings"] = new List<string>(h.Findings),
            };
        }

        static object HairStatus(CoreContext c)
        {
            var key = CommandKit.OptionalNode(c, "key");
            if (key != null) CommandKit.KeyKind.Chara.Check(key, "key");
            string part = CommandKit.OptString(c, "part");
            if (part != null && ClothPartKeys.Canonical(part) == null) throw CommandKit.BadArgs("part", "a part key", "no part \"" + part + "\": a part is " + ClothPartKeys.List());
            var ops = CommandKit.Ops(c);
            var rows = new List<object>();
            foreach (var n in Characters(c, key))
                foreach (var h in ops.HairStatus(n.Id, part) ?? new List<HairStatusRow>()) rows.Add(HairRow(h));
            return new BridgeReply().With("rows", rows).With("wind", ClothValues.WindObject(ops.ClothWorldBlock));
        }

        static object HairSet(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var r = CommandKit.Check(c, CommandKit.Ops(c).HairSet(n.Id, part, Values(c), CommandKit.Exec(c, StudioOps.Labels.HairPhysics)));
            return new BridgeReply().With("changed", new List<string>(r.Changed));
        }

        /// <summary>The wind values of hair.wind, in the order of the scene block.</summary>
        static readonly string[] WindNames =
        {
            ClothValues.WindSpeed, ClothValues.WindYaw, ClothValues.WindPitch, ClothValues.WindGust, ClothValues.WindGustPeriod, ClothValues.WindTurbulence, ClothValues.WindScale,
            ClothValues.WindSeed, ClothValues.WindMap,
        };

        static object HairWind(CoreContext c)
        {
            var values = new JObject();
            foreach (var name in WindNames)
            {
                var k = c.Args.Kind(name);
                if (k == ArgKind.Missing) continue;
                values[name] = k == ArgKind.Null ? JValue.CreateNull() : WetCommands.Raw(c, name);
            }
            float over = WetCommands.Number(c, "over") ?? 0f;
            var r = CommandKit.Check(c, CommandKit.Ops(c).HairWind(values, over, CommandKit.Exec(c, StudioOps.Labels.HairWind)));
            return new BridgeReply().With("wind", r.Value as JObject ?? ClothValues.WindObject(CommandKit.Ops(c).ClothWorldBlock));
        }

        static object HairPaint(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var at = At(c, "at");
            float? radius = WetCommands.Number(c, "radius");
            if (radius == null) throw new BridgeException(BridgeError.Missing("radius", ArgTypes.Float));
            string op = Kind(c, "op", null, StudioOps.HairPaintAdd, StudioOps.HairPaintSet, StudioOps.HairPaintErase);
            if (op == null) throw new BridgeException(BridgeError.Missing("op", ArgTypes.String));
            bool hasShape = !CommandKit.Absent(c, "shape"), hasAngle = !CommandKit.Absent(c, "angle");
            if (hasShape == hasAngle) throw CommandKit.BadArgs(hasShape ? "angle" : "shape", ArgTypes.Float, "give shape or angle (one of them names what is painted)");
            string channel = hasShape ? ClothPaintedChain.ShapeName : ClothPaintedChain.AngleName;
            float value = op == StudioOps.HairPaintErase ? 0f : WetCommands.Number(c, channel) ?? 0f;
            var r = CommandKit.Check(c, CommandKit.Ops(c).HairPaint(n.Id, part, at, radius.Value, channel, op, value,
                CommandKit.Exec(c, hasShape ? StudioOps.Labels.HairPaintShape : StudioOps.Labels.HairPaintAngle)));
            return new BridgeReply().With("painted", r.Value is int k ? k : 0);
        }

        static object HairNeighbors(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            string op = Kind(c, "op", null, StudioOps.HairNeighboursList, StudioOps.HairNeighboursAdd, StudioOps.HairNeighboursRemove, StudioOps.HairNeighboursReset);
            if (op == null) throw new BridgeException(BridgeError.Missing("op", ArgTypes.String));
            var r = CommandKit.Check(c, CommandKit.Ops(c).HairNeighbours(n.Id, part, op, CommandKit.OptString(c, "a"), CommandKit.OptString(c, "b"),
                CommandKit.Exec(c, StudioOps.Labels.HairNeighbours)));
            var row = r.Value as HairNeighboursRow ?? new HairNeighboursRow { Rule = "none" };
            return new BridgeReply().With("rule", row.Rule).With("pairs", row.Pairs.Select(p => new List<string>(p)).ToList())
                .With("rings", row.Rings.Select(p => new List<string>(p)).ToList());
        }

        static object HairCompare(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            string show = Kind(c, "show", null, StudioOps.HairShowGame, StudioOps.HairShowPhysics);
            if (show == null) throw new BridgeException(BridgeError.Missing("show", ArgTypes.String));
            CommandKit.Check(c, CommandKit.Ops(c).HairCompare(n.Id, part, show == StudioOps.HairShowGame));
            return new BridgeReply().With("show", show);
        }

        static object HairState(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var r = CommandKit.Check(c, CommandKit.Ops(c).HairState(n.Id, part));
            var s = (HairStateRow)r.Value;
            var pts = new List<object>(s.Positions.Length);
            foreach (var p in s.Positions) pts.Add(new[] { D(p.x), D(p.y), D(p.z) });
            return new BridgeReply().With("particles", pts).With("asleep", s.Asleep).With("body", s.Body).With("garments", s.Garments)
                .With("insideGarment", new List<int>(s.InsideGarment ?? new List<int>()));
        }
    }
}
