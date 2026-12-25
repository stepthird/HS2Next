// The cloth's pose driver: only its suspend is called (character and outfit thumbnails, the Studio default pose). While suspended a character's renderers
// draw their source meshes, its chains are DynamicBone chains again and its two stages are off; the resume puts the copies back, switches the chains to
// the foundation again and resets the live instances as after a jump.
using System;
using System.Runtime.CompilerServices;
using HS2Next.Save;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    public sealed class ClothDriver : ICharaPoseDriver
    {
        public static readonly ClothDriver Instance = new ClothDriver();

        static readonly ConditionalWeakTable<GameObject, ClothChara> charas = new ConditionalWeakTable<GameObject, ClothChara>();

        internal static void Bind(ClothChara c)
        {
            var root = c.R?.Root;
            if (!root) return;
            charas.Remove(root);
            charas.Add(root, c);
        }

        internal static void Unbind(ClothChara c)
        {
            var root = c.R?.Root;
            if (root && charas.TryGetValue(root, out var x) && x == c) charas.Remove(root);
        }

        public void Apply(CharaRealization r, CharaNodeState state, PoseApplyReason reason) { }
        public void OnChanged(CharaRealization r, string path) { }

        public IDisposable Suspend(GameObject charaRoot)
        {
            if (!charaRoot || !charas.TryGetValue(charaRoot, out var c) || c.Suspended || c.Empty) return null;
            c.Suspend();
            return new Resume(c);
        }

        sealed class Resume : IDisposable
        {
            ClothChara c;
            public Resume(ClothChara c) { this.c = c; }
            public void Dispose()
            {
                var x = c;
                c = null;
                x?.Resume();
            }
        }
    }
}
