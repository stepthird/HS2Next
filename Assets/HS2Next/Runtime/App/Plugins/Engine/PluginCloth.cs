// The cloth services of one plugin (the host side of HS2Next.Api.Unity.ICloth): the plugin's colliders go to the scene's cloth part, owned by this view; its handlers
// of Settled run behind the plugin's fault wrapper. The colliders stay across scenes (the part keeps them) until the plugin disposes them; when the plugin unloads, is
// disabled or faults, Close takes every one off and drops the handlers, and later calls throw. The reads take the character's block as it stands and the instances the
// part has built (7.4: the chain instances of the parts under hair physics); they apply nothing, so a plugin may call them from a stage. Main thread only.
using System;
using System.Collections.Generic;
using HS2Next.Api.Unity;
using HS2Next.Save;
using HS2Next.Scenes.Runtime;
using UnityEngine;

namespace HS2Next.App.Plugins.Engine
{
    /// <summary>One plugin's view of the cloth.</summary>
    public sealed class PluginCloth : ICloth
    {
        /// <summary>The highest friction a collider takes.</summary>
        public const float MaxFriction = 2f;

        readonly PluginGuard guard;
        readonly Func<SceneRuntime> runtime;
        readonly List<Handle> colliders = new List<Handle>();
        Action<string, string, bool> settled;
        ClothPart listening;
        bool closed;

        /// <param name="guard">The plugin's fault wrapper.</param>
        /// <param name="runtime">The current scene runtime, or null (no character then has cloth, and a collider cannot be added).</param>
        public PluginCloth(PluginGuard guard, Func<SceneRuntime> runtime)
        {
            this.guard = guard ?? throw new ArgumentNullException(nameof(guard));
            this.runtime = runtime ?? (() => null);
        }

        /// <summary>The colliders in place.</summary>
        public int Count => colliders.Count;

        ClothPart Part => runtime()?.GetPart<ClothPart>();

        void CheckOpen()
        {
            if (closed) throw new ObjectDisposedException("the plugin " + guard.Guid + " is unloaded");
        }

        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

        static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);

        /// <summary>What is wrong with a collider, or null.</summary>
        public static string Problem(ClothCollider c)
        {
            if (c.Shape != ClothShape.Sphere && c.Shape != ClothShape.Capsule && c.Shape != ClothShape.Box) return "Shape is Sphere, Capsule or Box";
            if (!Finite(c.Center) || !Finite(c.Axis) || !Finite(c.Size) || !Finite(c.Radius) || !Finite(c.Length)) return "a value is not a finite number";
            if (c.Radius < 0f || c.Length < 0f || c.Size.x < 0f || c.Size.y < 0f || c.Size.z < 0f) return "Radius, Length and Size are not below 0";
            if (!Finite(c.StaticFriction) || !Finite(c.KineticFriction) || c.StaticFriction < 0f || c.StaticFriction > MaxFriction || c.KineticFriction < 0f)
                return "the frictions are from 0 to " + MaxFriction;
            if (c.KineticFriction > c.StaticFriction) return "KineticFriction is not above StaticFriction";
            return null;
        }

        public IDisposable AddCollider(ClothCollider collider)
        {
            CheckOpen();
            string why = Problem(collider);
            if (why != null) throw new ArgumentException(why, nameof(collider));
            var part = Part ?? throw new InvalidOperationException("there is no scene to add a collider to");
            var axis = collider.Axis.sqrMagnitude > 0f ? collider.Axis.normalized : Vector3.up;
            var shape = new ClothExtraCollider
            {
                Shape = (int)collider.Shape, Follow = collider.Follow, Center = collider.Center, Axis = axis, Size = collider.Size, Radius = collider.Radius, Length = collider.Length,
                StaticFriction = collider.StaticFriction, KineticFriction = collider.KineticFriction,
            };
            var h = new Handle(this, part.AddCollider(shape));
            colliders.Add(h);
            return h;
        }

        public IReadOnlyList<ClothInstanceInfo> Instances(string nodeId)
        {
            CheckOpen();
            var list = new List<ClothInstanceInfo>();
            var rt = runtime();
            var part = rt?.GetPart<ClothPart>();
            var block = nodeId == null ? null : (rt?.Session.Model.Find(nodeId)?.State as CharaNodeState)?.Cloth;
            if (part == null || block == null) return list;
            foreach (var e in block.AppliedParts())
            {
                var i = part.Instance(nodeId, e.Key);
                if (i != null) list.Add(new ClothInstanceInfo { Part = e.Part, Renderer = e.Renderer, Mode = i.Mode, Particles = i.Particles, Settled = i.Settled });
            }
            return list;
        }

        public int ReadPositions(string nodeId, string part, string renderer, Vector3[] into)
        {
            CheckOpen();
            if (into == null) throw new ArgumentNullException(nameof(into));
            var rt = runtime();
            var p = rt?.GetPart<ClothPart>();
            var block = nodeId == null ? null : (rt?.Session.Model.Find(nodeId)?.State as CharaNodeState)?.Cloth;
            if (p == null || block == null) return 0;
            foreach (var e in block.AppliedParts())
                if (ClothPartKeys.Same(e.Part, part) && string.Equals(e.Renderer, renderer, StringComparison.Ordinal) && p.Instance(nodeId, e.Key) != null)
                    return p.ReadPositions(nodeId, e.Key, into);
            return 0;
        }

        public IReadOnlyList<ChainInfo> Chains(string nodeId)
        {
            CheckOpen();
            var list = new List<ChainInfo>();
            var p = Part;
            var c = nodeId == null ? null : p?.CharaState(nodeId);
            if (c == null) return list;
            foreach (var ch in c.Chains) list.Add(new ChainInfo { Part = ch.Part, Chains = ch.Chains.Count, Particles = ch.Particles, Active = ch.Active });
            return list;
        }

        public int ReadChain(string nodeId, string part, Vector3[] into)
        {
            CheckOpen();
            if (into == null) throw new ArgumentNullException(nameof(into));
            var ch = nodeId == null || part == null ? null : Part?.ChainInstanceOf(nodeId, part);
            if (ch == null) return 0;
            return Math.Min(ch.ReadPositions(into), into.Length);
        }

        public event Action<string, string, bool> Settled
        {
            add
            {
                CheckOpen();
                if (value == null) return;
                settled += value;
                Listen();
            }
            remove
            {
                settled -= value;
                if (settled == null) Unlisten();
            }
        }

        void Listen()
        {
            var part = Part;
            if (part == null || ReferenceEquals(part, listening)) return;
            Unlisten();
            part.SettleEnded += OnSettled;
            listening = part;
        }

        void Unlisten()
        {
            if (listening != null) listening.SettleEnded -= OnSettled;
            listening = null;
        }

        void OnSettled(string nodeId, ClothGarmentKey key, bool done)
        {
            var h = settled;
            if (closed || h == null || guard.Faulted) return;
            string partKey = key.Part;
            foreach (var d in h.GetInvocationList())
            {
                if (closed || guard.Faulted) return;
                var a = (Action<string, string, bool>)d;
                guard.Run("cloth settled", () => a(nodeId, partKey, done));
            }
        }

        /// <summary>The plugin leaves: its colliders go, its handlers are dropped, later calls throw. Idempotent.</summary>
        public void Close()
        {
            closed = true;
            foreach (var h in colliders.ToArray()) h.Dispose();
            colliders.Clear();
            settled = null;
            Unlisten();
        }

        sealed class Handle : IDisposable
        {
            readonly PluginCloth owner;
            IDisposable inner;

            public Handle(PluginCloth owner, IDisposable inner)
            {
                this.owner = owner;
                this.inner = inner;
            }

            public void Dispose()
            {
                var x = inner;
                if (x == null) return;
                inner = null;
                owner.colliders.Remove(this);
                x.Dispose();
            }
        }
    }
}
