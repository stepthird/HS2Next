// The test plugin of the cloth services (CC0-1.0). clothprobe.collider adds a collider to the cloth of the scene, in world space or following a scene node;
// clothprobe.remove disposes every collider it added, twice over; clothprobe.instances and clothprobe.read give a character's instances and the positions of one;
// clothprobe.listen counts the settle events; clothprobe.state reports the counts, kept across a disable and an enable. (7.4) clothprobe.chains and
// clothprobe.readchain give a character's parts under hair physics and the positions of one part's chain points.
using System;
using System.Collections.Generic;
using HS2Next.Api.Bridge;
using HS2Next.Api.Plugins;
using HS2Next.Api.Unity;
using UnityEngine;

namespace Stp3.Test.ClothProbe
{
    public sealed class ClothProbePlugin : IPlugin
    {
        /// <summary>The settle events in order, as "node part settled"; static, so that a disable and an enable keep them.</summary>
        static readonly List<string> Events = new List<string>();
        static int loads, unloads;

        readonly List<IDisposable> added = new List<IDisposable>();
        IPluginContext ctx;
        bool listening;

        public void Load(IPluginContext context)
        {
            ctx = context;
            loads++;
            context.Commands.Register(new CommandSpec("clothprobe.state", "The probe's counts.").WithFlags(CommandFlags.ReadOnly), _ =>
            {
                return new Dictionary<string, object>
                {
                    ["unity"] = ctx.Unity() != null, ["cloth"] = ctx.Unity()?.Cloth != null, ["colliders"] = added.Count, ["listening"] = listening,
                    ["events"] = Events.ToArray(), ["loads"] = loads, ["unloads"] = unloads,
                };
            });
            context.Commands.Register(new CommandSpec("clothprobe.clear", "Forgets the settle events."), _ =>
            {
                Events.Clear();
                return new Dictionary<string, object>();
            });
            context.Commands.Register(new CommandSpec("clothprobe.collider", "Adds a collider to the cloth of the scene.")
                .Arg("shape", ArgTypes.String, "Sphere, Capsule or Box")
                .Arg("center", ArgTypes.ArrayOf(ArgTypes.Float), "[x, y, z], in the followed node's space or the world's")
                .Arg("axis", ArgTypes.ArrayOf(ArgTypes.Float), "the capsule's direction")
                .Arg("radius", ArgTypes.Float, "the sphere's or the capsule's radius")
                .Arg("length", ArgTypes.Float, "the capsule's length")
                .Arg("size", ArgTypes.ArrayOf(ArgTypes.Float), "the box's edges")
                .Arg("follow", ArgTypes.String, "a scene node the collider moves with")
                .Arg("staticFriction", ArgTypes.Float, "0 to 2")
                .Arg("kineticFriction", ArgTypes.Float, "0 to the static friction"), c =>
            {
                var col = new ClothCollider
                {
                    Shape = c.Args.Get("shape", ClothShape.Sphere),
                    Center = V(c.Args.Get<float[]>("center")),
                    Axis = V(c.Args.Get<float[]>("axis")),
                    Radius = c.Args.Get("radius", 0.1f),
                    Length = c.Args.Get("length", 0f),
                    Size = V(c.Args.Get<float[]>("size")),
                    StaticFriction = c.Args.Get("staticFriction", 0.7f),
                    KineticFriction = c.Args.Get("kineticFriction", 0.6f),
                };
                string follow = c.Args.Get<string>("follow", null);
                if (follow != null)
                {
                    var o = ctx.Unity().NodeObject(follow);
                    if (o == null) return new Dictionary<string, object> { ["added"] = false, ["why"] = "no node" };
                    col.Follow = o.transform;
                }
                try
                {
                    added.Add(ctx.Unity().Cloth.AddCollider(col));
                    return new Dictionary<string, object> { ["added"] = true, ["colliders"] = added.Count };
                }
                catch (ArgumentException e) { return new Dictionary<string, object> { ["added"] = false, ["why"] = e.GetType().Name }; }
            });
            context.Commands.Register(new CommandSpec("clothprobe.remove", "Takes every collider off, twice over."), _ =>
            {
                foreach (var t in added) { t.Dispose(); t.Dispose(); }
                int n = added.Count;
                added.Clear();
                return new Dictionary<string, object> { ["removed"] = n };
            });
            context.Commands.Register(new CommandSpec("clothprobe.instances", "A character's cloth instances.").WithFlags(CommandFlags.ReadOnly)
                .Arg("key", ArgTypes.String, "the character's node", required: true), c =>
            {
                var list = new List<object>();
                foreach (var i in ctx.Unity().Cloth.Instances(c.Args.Require<string>("key")))
                    list.Add(new Dictionary<string, object> { ["part"] = i.Part, ["renderer"] = i.Renderer, ["mode"] = i.Mode, ["particles"] = i.Particles, ["settled"] = i.Settled });
                return new Dictionary<string, object> { ["instances"] = list };
            });
            context.Commands.Register(new CommandSpec("clothprobe.read", "The positions of one instance's particles: how many, the first, their sum, and all with all.").WithFlags(CommandFlags.ReadOnly)
                .Arg("key", ArgTypes.String, "the character's node", required: true)
                .Arg("part", ArgTypes.String, "the part key", required: true)
                .Arg("renderer", ArgTypes.String, "the renderer", required: true)
                .Arg("size", ArgTypes.Int, "the array's length")
                .Arg("all", ArgTypes.Bool, "every position"), c =>
            {
                var into = new Vector3[Math.Max(0, c.Args.Get("size", 100000))];
                int n = ctx.Unity().Cloth.ReadPositions(c.Args.Require<string>("key"), c.Args.Require<string>("part"), c.Args.Require<string>("renderer"), into);
                double sx = 0, sy = 0, sz = 0;
                var all = c.Args.Get("all", false) ? new List<float[]>() : null;
                for (int i = 0; i < n; i++)
                {
                    sx += into[i].x;
                    sy += into[i].y;
                    sz += into[i].z;
                    all?.Add(new[] { into[i].x, into[i].y, into[i].z });
                }
                var reply = new Dictionary<string, object>
                {
                    ["count"] = n, ["first"] = n > 0 ? new[] { into[0].x, into[0].y, into[0].z } : null, ["sum"] = new[] { sx, sy, sz },
                };
                if (all != null) reply["positions"] = all;
                return reply;
            });
            context.Commands.Register(new CommandSpec("clothprobe.chains", "A character's parts under hair physics.").WithFlags(CommandFlags.ReadOnly)
                .Arg("key", ArgTypes.String, "the character's node", required: true), c =>
            {
                var list = new List<object>();
                foreach (var i in ctx.Unity().Cloth.Chains(c.Args.Require<string>("key")))
                    list.Add(new Dictionary<string, object> { ["part"] = i.Part, ["chains"] = i.Chains, ["particles"] = i.Particles, ["active"] = i.Active });
                return new Dictionary<string, object> { ["chains"] = list };
            });
            context.Commands.Register(new CommandSpec("clothprobe.readchain", "The positions of one part's chain points: how many, the first, their sum, and all with all.").WithFlags(CommandFlags.ReadOnly)
                .Arg("key", ArgTypes.String, "the character's node", required: true)
                .Arg("part", ArgTypes.String, "the part key", required: true)
                .Arg("size", ArgTypes.Int, "the array's length")
                .Arg("all", ArgTypes.Bool, "every position"), c =>
            {
                var into = new Vector3[Math.Max(0, c.Args.Get("size", 100000))];
                int n = ctx.Unity().Cloth.ReadChain(c.Args.Require<string>("key"), c.Args.Require<string>("part"), into);
                double sx = 0, sy = 0, sz = 0;
                var all = c.Args.Get("all", false) ? new List<float[]>() : null;
                for (int i = 0; i < n; i++)
                {
                    sx += into[i].x;
                    sy += into[i].y;
                    sz += into[i].z;
                    all?.Add(new[] { into[i].x, into[i].y, into[i].z });
                }
                var reply = new Dictionary<string, object>
                {
                    ["count"] = n, ["first"] = n > 0 ? new[] { into[0].x, into[0].y, into[0].z } : null, ["sum"] = new[] { sx, sy, sz },
                };
                if (all != null) reply["positions"] = all;
                return reply;
            });
            context.Commands.Register(new CommandSpec("clothprobe.listen", "Counts the settle events from now on."), _ =>
            {
                if (!listening) ctx.Unity().Cloth.Settled += OnSettled;
                listening = true;
                return new Dictionary<string, object> { ["listening"] = true };
            });
        }

        static Vector3 V(float[] a) => a != null && a.Length == 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;

        static void OnSettled(string nodeId, string part, bool settled) => Events.Add(nodeId + " " + part + " " + (settled ? "true" : "false"));

        public void Unload() => unloads++;
    }
}
