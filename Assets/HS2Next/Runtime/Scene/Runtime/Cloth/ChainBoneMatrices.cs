// ChainBoneMatrices (K13 R1, the lead's 05:1x): a renderer's skin matrices (bone.localToWorldMatrix x bindpose) gathered by a Burst
// IJobParallelForTransform (read-only access) instead of a managed loop on the main thread. The product per element in the same order as
// Matrix4x4's operator (m_ij = a_i0 b_0j + a_i1 b_1j + a_i2 b_2j + a_i3 b_3j, strict floats); a missing bone keeps the identity.
using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;

namespace HS2Next.Scenes.Runtime
{
    public sealed class ChainBoneMatrices : IDisposable
    {
        /// <summary>Tests only (the control; never set by the product, not a user value): false gathers by the managed loop.</summary>
        public static bool UseJob = true;

        readonly Transform[] bones;
        readonly Matrix4x4[] bind;
        TransformAccessArray access;
        NativeArray<float4x4> bindN;
        NativeArray<int> map;
        readonly int[] missing;

        public ChainBoneMatrices(Transform[] bones, Matrix4x4[] bind)
        {
            this.bones = bones ?? new Transform[0];
            this.bind = bind ?? new Matrix4x4[0];
            var valid = new System.Collections.Generic.List<int>();
            var miss = new System.Collections.Generic.List<int>();
            for (int k = 0; k < this.bind.Length; k++)
            {
                if (k < this.bones.Length && this.bones[k]) valid.Add(k);
                else miss.Add(k);
            }
            missing = miss.ToArray();
            var ts = new Transform[valid.Count];
            for (int i = 0; i < valid.Count; i++) ts[i] = this.bones[valid[i]];
            access = new TransformAccessArray(ts);
            map = new NativeArray<int>(valid.ToArray(), Allocator.Persistent);
            bindN = new NativeArray<float4x4>(this.bind.Length, Allocator.Persistent);
            for (int k = 0; k < this.bind.Length; k++) bindN[k] = (float4x4)this.bind[k];
        }

        /// <summary>The frame's matrices into <paramref name="skin"/> (its length the bindposes'); complete the handle before reading it.</summary>
        public JobHandle Schedule(NativeArray<float4x4> skin, JobHandle dependsOn = default)
        {
            for (int i = 0; i < missing.Length; i++) skin[missing[i]] = float4x4.identity;
            if (!UseJob)
            {
                dependsOn.Complete();
                for (int i = 0; i < map.Length; i++) { int k = map[i]; skin[k] = (float4x4)(bones[k].localToWorldMatrix * bind[k]); }
                return default;
            }
            return new GatherJob { Bind = bindN, Map = map, Out = skin }.ScheduleReadOnly(access, 32, dependsOn);
        }

        public void Dispose()
        {
            if (access.isCreated) access.Dispose();
            if (bindN.IsCreated) bindN.Dispose();
            if (map.IsCreated) map.Dispose();
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct GatherJob : IJobParallelForTransform
        {
            [ReadOnly] public NativeArray<float4x4> Bind;
            [ReadOnly] public NativeArray<int> Map;
            [NativeDisableParallelForRestriction, WriteOnly] public NativeArray<float4x4> Out;

            public void Execute(int i, TransformAccess t)
            {
                int k = Map[i];
                float4x4 a = (float4x4)t.localToWorldMatrix, b = Bind[k];
                // Matrix4x4's operator order, element by element (a row of a times a column of b, left to right)
                float4x4 r;
                r.c0 = new float4(
                    a.c0.x * b.c0.x + a.c1.x * b.c0.y + a.c2.x * b.c0.z + a.c3.x * b.c0.w,
                    a.c0.y * b.c0.x + a.c1.y * b.c0.y + a.c2.y * b.c0.z + a.c3.y * b.c0.w,
                    a.c0.z * b.c0.x + a.c1.z * b.c0.y + a.c2.z * b.c0.z + a.c3.z * b.c0.w,
                    a.c0.w * b.c0.x + a.c1.w * b.c0.y + a.c2.w * b.c0.z + a.c3.w * b.c0.w);
                r.c1 = new float4(
                    a.c0.x * b.c1.x + a.c1.x * b.c1.y + a.c2.x * b.c1.z + a.c3.x * b.c1.w,
                    a.c0.y * b.c1.x + a.c1.y * b.c1.y + a.c2.y * b.c1.z + a.c3.y * b.c1.w,
                    a.c0.z * b.c1.x + a.c1.z * b.c1.y + a.c2.z * b.c1.z + a.c3.z * b.c1.w,
                    a.c0.w * b.c1.x + a.c1.w * b.c1.y + a.c2.w * b.c1.z + a.c3.w * b.c1.w);
                r.c2 = new float4(
                    a.c0.x * b.c2.x + a.c1.x * b.c2.y + a.c2.x * b.c2.z + a.c3.x * b.c2.w,
                    a.c0.y * b.c2.x + a.c1.y * b.c2.y + a.c2.y * b.c2.z + a.c3.y * b.c2.w,
                    a.c0.z * b.c2.x + a.c1.z * b.c2.y + a.c2.z * b.c2.z + a.c3.z * b.c2.w,
                    a.c0.w * b.c2.x + a.c1.w * b.c2.y + a.c2.w * b.c2.z + a.c3.w * b.c2.w);
                r.c3 = new float4(
                    a.c0.x * b.c3.x + a.c1.x * b.c3.y + a.c2.x * b.c3.z + a.c3.x * b.c3.w,
                    a.c0.y * b.c3.x + a.c1.y * b.c3.y + a.c2.y * b.c3.z + a.c3.y * b.c3.w,
                    a.c0.z * b.c3.x + a.c1.z * b.c3.y + a.c2.z * b.c3.z + a.c3.z * b.c3.w,
                    a.c0.w * b.c3.x + a.c1.w * b.c3.y + a.c2.w * b.c3.z + a.c3.w * b.c3.w);
                Out[k] = r;
            }
        }
    }
}
