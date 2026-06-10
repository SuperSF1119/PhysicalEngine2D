using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Transforms;

namespace CustomECS.Bridge
{
    /// <summary>
    /// Unity ECS ISystem：从 Custom ECS 异步同步 Transform 数据到 Unity Entity 池。
    ///
    /// 工作流程：
    ///  1. MonoBehaviour.Update() 填充 SharedStatic&lt;SyncFrameData&gt;
    ///     （Chunk 描述符指针 + SimJob 依赖句柄 + SyncBuffer 指针）
    ///  2. 本 System 在 SimulationSystemGroup 中、TransformSystemGroup 之前执行
    ///  3. Schedule GatherTransformsJob（并行逐 Chunk 从 Custom ECS SoA 读取 → SyncBuffer）
    ///  4. Schedule ScatterTransformJob（并行逐 Entity 从 SyncBuffer → Unity LocalTransform）
    ///  5. Unity 自动在 TransformSystem 前 Complete，主线程零阻塞
    ///
    /// 依赖链：SimJob(Custom ECS) → GatherJob → ScatterJob → TransformSystem(Unity)
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(TransformSystemGroup))]
    public partial struct PoolSyncSystem : ISystem
    {
        private EntityQuery _poolQuery;

        /// <summary>
        /// 创建 Pool Entity 查询（PoolTag + LocalTransform 可读写）。
        /// RequireForUpdate 确保无 Pool Entity 时系统不执行。
        /// </summary>
        public void OnCreate(ref SystemState state)
        {
            _poolQuery = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<PoolTag>()
                .WithAllRW<LocalTransform>()
                .Build(ref state);
            state.RequireForUpdate(_poolQuery);
        }

        /// <summary>
        /// 每帧执行：读取 SharedStatic，链式调度 Gather + Scatter Job。
        /// 不调用 Complete()，依赖由 Unity Job System 自动管理。
        /// </summary>
        [BurstCompile]
        public unsafe void OnUpdate(ref SystemState state)
        {
            ref var shared = ref SyncShared.FrameData.Data;
            if (!shared.IsValid || shared.DescriptorCount == 0 || shared.SyncBufferLength == 0)
                return;

            state.Dependency = JobHandle.CombineDependencies(
                state.Dependency, shared.SimJobHandle);

            var gatherJob = new GatherTransformsJob
            {
                Descriptors = shared.Descriptors,
                SyncBuffer = shared.SyncBuffer,
                SyncBufferLength = shared.SyncBufferLength
            };
            var gatherHandle = gatherJob.Schedule(
                shared.DescriptorCount, 4, state.Dependency);

            var scatterJob = new ScatterTransformJob
            {
                Source = shared.SyncBuffer,
                SourceLength = shared.SyncBufferLength
            };
            state.Dependency = scatterJob.ScheduleParallel(_poolQuery, gatherHandle);
        }

        /// <summary>
        /// 系统销毁时无需额外清理（所有 Native 资源由 MonoBehaviour 管理）。
        /// </summary>
        public void OnDestroy(ref SystemState state) { }
    }

    /// <summary>
    /// Burst 并行 Job：逐 Custom ECS Chunk 从 SoA 列收集 Position + Rotation 到 SyncBuffer。
    /// 每个 Chunk 写入不重叠的 SyncBuffer 区段（由 StartOutput 和 Count 界定），可安全并行。
    ///
    /// 无分支：死实体通过 alive*pos + (1-alive)*far 隐藏，旋转乘以 alive 归零为 identity。
    /// </summary>
    [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    [NoAlias]
    public unsafe struct GatherTransformsJob : IJobParallelFor
    {
        /// <summary>Chunk 描述符数组指针（由 MonoBehaviour 每帧填充）。</summary>
        [ReadOnly] [NoAlias] [NativeDisableUnsafePtrRestriction]
        public ChunkSyncDescriptor* Descriptors;

        /// <summary>输出 LocalTransform 缓冲区指针（与 Unity Pool Entity 一一对应）。</summary>
        [NoAlias] [NativeDisableUnsafePtrRestriction]
        public LocalTransform* SyncBuffer;

        /// <summary>SyncBuffer 总长度（边界保护）。</summary>
        public int SyncBufferLength;

        /// <summary>
        /// 处理单个 Custom ECS Chunk：从 SoA 列读取 Position/Rotation，
        /// 乘以 alive 掩码后写入 SyncBuffer 对应区段。
        /// </summary>
        public void Execute(int chunkIdx)
        {
            var desc = Descriptors[chunkIdx];
            int start = desc.StartOutput;
            int count = desc.Count;
            int remaining = SyncBufferLength - start;
            if (remaining <= 0 || count <= 0)
                return;
            if (count > remaining)
                count = remaining;

            LocalTransform* output = SyncBuffer + start;
            if (desc.RotX != null)
            {
                GatherPositionRotation(
                    desc.PosX, desc.PosY, desc.PosZ,
                    desc.RotX, desc.RotY, desc.RotZ,
                    desc.AliveMask, count, output);
            }
            else
            {
                GatherPositionOnly(
                    desc.PosX, desc.PosY, desc.PosZ,
                    desc.AliveMask, count, output);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void GatherPositionRotation(
            [NoAlias] float* px,
            [NoAlias] float* py,
            [NoAlias] float* pz,
            [NoAlias] float* rx,
            [NoAlias] float* ry,
            [NoAlias] float* rz,
            [NoAlias] ulong* mask,
            int count,
            [NoAlias] LocalTransform* output)
        {
#if !UNITY_ANDROID && !UNITY_IOS
            if (X86.Sse2.IsSse2Supported)
            {
                GatherPositionRotation_Sse2(px, py, pz, rx, ry, rz, mask, count, output);
                return;
            }
#endif
            GatherPositionRotation_Scalar(px, py, pz, rx, ry, rz, mask, count, output);
        }

#if !UNITY_ANDROID && !UNITY_IOS
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void GatherPositionRotation_Sse2(
            [NoAlias] float* px,
            [NoAlias] float* py,
            [NoAlias] float* pz,
            [NoAlias] float* rx,
            [NoAlias] float* ry,
            [NoAlias] float* rz,
            [NoAlias] ulong* mask,
            int count,
            [NoAlias] LocalTransform* output)
        {
            var oneInt = X86.Sse2.set1_epi32(1);
            var zeroInt = X86.Sse2.setzero_si128();
            var bitMask = X86.Sse2.set_epi32(8, 4, 2, 1);
            var one = X86.Sse.set1_ps(1f);
            var hidden = X86.Sse.set1_ps(99999f);
#if CUSTOM_ECS_BRIDGE_ENABLE_PREFETCH && UNITY_BURST_EXPERIMENTAL_PREFETCH_INTRINSIC
            const int prefetchDistance = 32;
#endif

            int i = 0;
            int aligned = count & ~3;

            for (; i < aligned; i += 4)
            {
#if CUSTOM_ECS_BRIDGE_ENABLE_PREFETCH && UNITY_BURST_EXPERIMENTAL_PREFETCH_INTRINSIC
                PrefetchPositionRotation(px, py, pz, rx, ry, rz, i + prefetchDistance);
#endif

                var af = BitMaskExpand.Expand4ToFloatV128_Sse2(
                    (uint)(mask[i >> 6] >> (i & 63)),
                    bitMask, zeroInt, oneInt);
                var dead = X86.Sse.mul_ps(hidden, X86.Sse.sub_ps(one, af));

                var posX = X86.Sse.add_ps(X86.Sse.mul_ps(X86.Sse.loadu_ps(px + i), af), dead);
                var posY = X86.Sse.add_ps(X86.Sse.mul_ps(X86.Sse.loadu_ps(py + i), af), dead);
                var posZ = X86.Sse.add_ps(X86.Sse.mul_ps(X86.Sse.loadu_ps(pz + i), af), dead);
                var rotX = X86.Sse.mul_ps(X86.Sse.loadu_ps(rx + i), af);
                var rotY = X86.Sse.mul_ps(X86.Sse.loadu_ps(ry + i), af);
                var rotZ = X86.Sse.mul_ps(X86.Sse.loadu_ps(rz + i), af);

                EulerXYZ4(rotX, rotY, rotZ, out var quatX, out var quatY, out var quatZ, out var quatW);
                StoreTransform4(output + i, posX, posY, posZ, quatX, quatY, quatZ, quatW);
            }

            for (; i < count; i++)
            {
                float af = (float)((mask[i >> 6] >> (i & 63)) & 1UL);
                float dead = 99999f * (1f - af);

                output[i] = new LocalTransform
                {
                    Position = new float3(
                        px[i] * af + dead,
                        py[i] * af + dead,
                        pz[i] * af + dead),
                    Rotation = quaternion.EulerXYZ(rx[i] * af, ry[i] * af, rz[i] * af),
                    Scale = 1f
                };
            }
        }

#if CUSTOM_ECS_BRIDGE_ENABLE_PREFETCH && UNITY_BURST_EXPERIMENTAL_PREFETCH_INTRINSIC
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void PrefetchPositionRotation(
            [NoAlias] float* px,
            [NoAlias] float* py,
            [NoAlias] float* pz,
            [NoAlias] float* rx,
            [NoAlias] float* ry,
            [NoAlias] float* rz,
            int i)
        {
            Common.Prefetch(px + i, Common.ReadWrite.Read, Common.Locality.ModerateTemporalLocality);
            Common.Prefetch(py + i, Common.ReadWrite.Read, Common.Locality.ModerateTemporalLocality);
            Common.Prefetch(pz + i, Common.ReadWrite.Read, Common.Locality.ModerateTemporalLocality);
            Common.Prefetch(rx + i, Common.ReadWrite.Read, Common.Locality.ModerateTemporalLocality);
            Common.Prefetch(ry + i, Common.ReadWrite.Read, Common.Locality.ModerateTemporalLocality);
            Common.Prefetch(rz + i, Common.ReadWrite.Read, Common.Locality.ModerateTemporalLocality);
        }
#endif

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void StoreTransform4(
            [NoAlias] LocalTransform* output,
            v128 posX,
            v128 posY,
            v128 posZ,
            float4 quatX,
            float4 quatY,
            float4 quatZ,
            float4 quatW)
        {
            output[0] = new LocalTransform
            {
                Position = new float3(posX.Float0, posY.Float0, posZ.Float0),
                Rotation = new quaternion(quatX.x, quatY.x, quatZ.x, quatW.x),
                Scale = 1f
            };
            output[1] = new LocalTransform
            {
                Position = new float3(posX.Float1, posY.Float1, posZ.Float1),
                Rotation = new quaternion(quatX.y, quatY.y, quatZ.y, quatW.y),
                Scale = 1f
            };
            output[2] = new LocalTransform
            {
                Position = new float3(posX.Float2, posY.Float2, posZ.Float2),
                Rotation = new quaternion(quatX.z, quatY.z, quatZ.z, quatW.z),
                Scale = 1f
            };
            output[3] = new LocalTransform
            {
                Position = new float3(posX.Float3, posY.Float3, posZ.Float3),
                Rotation = new quaternion(quatX.w, quatY.w, quatZ.w, quatW.w),
                Scale = 1f
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void EulerXYZ4(
            v128 rotX,
            v128 rotY,
            v128 rotZ,
            out float4 quatX,
            out float4 quatY,
            out float4 quatZ,
            out float4 quatW)
        {
            math.sincos(0.5f * new float4(rotX.Float0, rotX.Float1, rotX.Float2, rotX.Float3), out var sx, out var cx);
            math.sincos(0.5f * new float4(rotY.Float0, rotY.Float1, rotY.Float2, rotY.Float3), out var sy, out var cy);
            math.sincos(0.5f * new float4(rotZ.Float0, rotZ.Float1, rotZ.Float2, rotZ.Float3), out var sz, out var cz);

            quatX = sx * cy * cz - sy * sz * cx;
            quatY = sy * cx * cz + sx * sz * cy;
            quatZ = sz * cx * cy - sx * sy * cz;
            quatW = cx * cy * cz + sy * sz * sx;
        }
#endif

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void GatherPositionRotation_Scalar(
            [NoAlias] float* px,
            [NoAlias] float* py,
            [NoAlias] float* pz,
            [NoAlias] float* rx,
            [NoAlias] float* ry,
            [NoAlias] float* rz,
            [NoAlias] ulong* mask,
            int count,
            [NoAlias] LocalTransform* output)
        {
            const float hidden = 99999f;
            int i = 0;
            while (i < count)
            {
                int bitOffset = i & 63;
                ulong bits = mask[i >> 6] >> bitOffset;
                int end = math.min(count, i + 64 - bitOffset);

                for (; i < end; i++)
                {
                    float af = (float)(bits & 1UL);
                    bits >>= 1;
                    float dead = hidden * (1f - af);

                    output[i] = new LocalTransform
                    {
                        Position = new float3(
                            px[i] * af + dead,
                            py[i] * af + dead,
                            pz[i] * af + dead),
                        Rotation = quaternion.EulerXYZ(rx[i] * af, ry[i] * af, rz[i] * af),
                        Scale = 1f
                    };
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void GatherPositionOnly(
            [NoAlias] float* px,
            [NoAlias] float* py,
            [NoAlias] float* pz,
            [NoAlias] ulong* mask,
            int count,
            [NoAlias] LocalTransform* output)
        {
            const float hidden = 99999f;
            quaternion identity = quaternion.identity;
            int i = 0;
            while (i < count)
            {
                int bitOffset = i & 63;
                ulong bits = mask[i >> 6] >> bitOffset;
                int end = math.min(count, i + 64 - bitOffset);

                for (; i < end; i++)
                {
                    float af = (float)(bits & 1UL);
                    bits >>= 1;
                    float dead = hidden * (1f - af);

                    output[i] = new LocalTransform
                    {
                        Position = new float3(
                            px[i] * af + dead,
                            py[i] * af + dead,
                            pz[i] * af + dead),
                        Rotation = identity,
                        Scale = 1f
                    };
                }
            }
        }
    }

    /// <summary>
    /// Burst IJobEntity：将 SyncBuffer 中的 LocalTransform 逐实体写入 Unity Entity 的 LocalTransform 组件。
    /// [EntityIndexInQuery] 提供查询内的全局实体索引，与 SyncBuffer 下标一一对应。
    /// ScheduleParallel 在多个 Worker Thread 上并行执行。
    /// </summary>
    [BurstCompile]
    public unsafe partial struct ScatterTransformJob : IJobEntity
    {
        /// <summary>SyncBuffer 指针（由 GatherTransformsJob 填充）。</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction]
        public LocalTransform* Source;

        /// <summary>SyncBuffer 总长度（边界保护）。</summary>
        public int SourceLength;

        /// <summary>
        /// 将 SyncBuffer[idx] 写入对应 Unity Entity 的 LocalTransform。
        /// idx 由 [EntityIndexInQuery] 自动提供，保证与 Pool 创建顺序一致。
        /// </summary>
        void Execute([EntityIndexInQuery] int idx, ref LocalTransform lt)
        {
            if (idx < SourceLength)
                lt = Source[idx];
        }
    }
}
