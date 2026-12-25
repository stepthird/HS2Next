// The cloth services (engine side of the plugin Api; experimental: they may change in any minor release): a plugin's colliders, which every cloth and chain
// instance of the scene collides with, and a read of a character's cloth instances and of its chains under hair physics. What the cloth does is the scene's: a
// plugin adds obstacles and reads the result; the solver, the drape and the history stay the app's. The commands cloth.* and hair.* reach a plugin through
// ctx.Request.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace HS2Next.Api.Unity
{
    /// <summary>A plugin's colliders for the cloth of the scene, and a read of its instances. Main thread only. Implemented by the host.</summary>
    [Experimental("the cloth services may change in any minor release")]
    public interface ICloth
    {
        /// <summary>
        /// Adds a collider that every cloth and chain instance of the scene collides with, from the next solve on. One way: the cloth never moves it. The collider
        /// is read where it stands at every solve, through <see cref="ClothCollider.Follow"/> when set. It stays across scenes until it is disposed; every collider of
        /// a plugin goes when the plugin unloads, is disabled or faults.
        /// </summary>
        /// <param name="collider">The shape, its place and its friction.</param>
        /// <returns>Takes the collider off when disposed; later calls do nothing.</returns>
        /// <exception cref="ArgumentException">A radius, a length or a size below 0, a friction outside 0 to 2 or a kinetic friction above the static one.</exception>
        IDisposable AddCollider(ClothCollider collider);

        /// <summary>The cloth instances of a character node, in the order of its parts and renderers; empty when it has none or is no built character.</summary>
        /// <param name="nodeId">The scene node of the character.</param>
        IReadOnlyList<ClothInstanceInfo> Instances(string nodeId);

        /// <summary>
        /// Copies the world positions of an instance's particles into <paramref name="into"/>: a live instance's as last solved; a still instance's drape skinned
        /// with the bones as they stand at the call. Returns how many were written: the instance's particles or the array's length, whichever is smaller, and 0
        /// when there is no such instance. <see cref="ClothInstanceInfo.Particles"/> gives the count.
        /// </summary>
        /// <param name="nodeId">The scene node of the character.</param>
        /// <param name="part">The part key: clothes:&lt;kind&gt;, hair:&lt;part&gt; or acc:&lt;id&gt;, as <see cref="ClothInstanceInfo.Part"/> gives it.</param>
        /// <param name="renderer">The renderer's name, as <see cref="ClothInstanceInfo.Renderer"/> gives it.</param>
        /// <param name="into">Receives the positions.</param>
        int ReadPositions(string nodeId, string part, string renderer, Vector3[] into);

        /// <summary>The parts of a character node whose chains are under hair physics, in the order of their part keys; empty when it has none or is no built character.</summary>
        /// <param name="nodeId">The scene node of the character.</param>
        IReadOnlyList<ChainInfo> Chains(string nodeId);

        /// <summary>
        /// Copies the world positions of a part's chain particles, as last solved, into <paramref name="into"/> (the chains in the order of the part, each chain's
        /// particles root first, tips included). Returns how many were written: the part's particles or the array's length, whichever is smaller, and 0 when the
        /// part's chains are not under hair physics. <see cref="ChainInfo.Particles"/> gives the count.
        /// </summary>
        /// <param name="nodeId">The scene node of the character.</param>
        /// <param name="part">The part key, as <see cref="ChainInfo.Part"/> gives it.</param>
        /// <param name="into">Receives the positions.</param>
        int ReadChain(string nodeId, string part, Vector3[] into);

        /// <summary>A settle of one instance ended (the node id, the part key, whether it came to rest before its last step). Not raised for a settle that was cancelled.</summary>
        event Action<string, string, bool> Settled;
    }

    /// <summary>The shape of a <see cref="ClothCollider"/>.</summary>
    [Experimental("the cloth services may change in any minor release")]
    public enum ClothShape
    {
        /// <summary>A sphere of <see cref="ClothCollider.Radius"/> at <see cref="ClothCollider.Center"/>.</summary>
        Sphere,
        /// <summary>A capsule: the points within <see cref="ClothCollider.Radius"/> of the segment of <see cref="ClothCollider.Length"/> along <see cref="ClothCollider.Axis"/>, centred on <see cref="ClothCollider.Center"/>.</summary>
        Capsule,
        /// <summary>A box of <see cref="ClothCollider.Size"/> (full edge lengths) at <see cref="ClothCollider.Center"/>, turned with <see cref="ClothCollider.Follow"/>.</summary>
        Box,
    }

    /// <summary>A collider a plugin adds to the cloth of the scene (<see cref="ICloth.AddCollider"/>). Units are the scene's (1 unit = 10 cm).</summary>
    [Experimental("the cloth services may change in any minor release")]
    public struct ClothCollider
    {
        /// <summary>The shape.</summary>
        public ClothShape Shape;
        /// <summary>The transform the collider moves with; <see cref="Center"/>, <see cref="Axis"/> and the box's axes are in its space (its scale included). Null: world space.</summary>
        public Transform Follow;
        /// <summary>The centre.</summary>
        public Vector3 Center;
        /// <summary>The capsule's direction (normalized by the host; zero means up).</summary>
        public Vector3 Axis;
        /// <summary>The sphere's and the capsule's radius.</summary>
        public float Radius;
        /// <summary>The capsule's length between the centres of its two end spheres.</summary>
        public float Length;
        /// <summary>The box's full edge lengths.</summary>
        public Vector3 Size;
        /// <summary>The friction that holds cloth at rest on it, 0 to 2 (the body's is 0.7).</summary>
        public float StaticFriction;
        /// <summary>The friction while cloth slides on it, 0 to <see cref="StaticFriction"/> (the body's is 0.6).</summary>
        public float KineticFriction;
    }

    /// <summary>A cloth instance of a character (<see cref="ICloth.Instances"/>): one worn renderer of a part.</summary>
    [Experimental("the cloth services may change in any minor release")]
    public struct ClothInstanceInfo
    {
        /// <summary>The part key: clothes:&lt;kind&gt;, hair:&lt;part&gt; or acc:&lt;id&gt;.</summary>
        public string Part;
        /// <summary>The renderer's name.</summary>
        public string Renderer;
        /// <summary>still (a drape that settles when asked and is kept) or live (solved every frame).</summary>
        public string Mode;
        /// <summary>How many particles it has.</summary>
        public int Particles;
        /// <summary>True when its last settle came to rest before its last step.</summary>
        public bool Settled;
    }

    /// <summary>A part of a character whose dynamic-bone chains are under hair physics (<see cref="ICloth.Chains"/>).</summary>
    [Experimental("the cloth services may change in any minor release")]
    public struct ChainInfo
    {
        /// <summary>The part key: clothes:&lt;kind&gt;, hair:&lt;part&gt; or acc:&lt;id&gt;.</summary>
        public string Part;
        /// <summary>How many chains the part has under hair physics.</summary>
        public int Chains;
        /// <summary>How many particles they have (roots and tips included).</summary>
        public int Particles;
        /// <summary>False while the chains are switched off (an FK group, the physics switch, or the game's swing shown for comparison).</summary>
        public bool Active;
    }
}
