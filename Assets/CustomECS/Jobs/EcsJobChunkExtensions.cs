using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace CustomECS
{
    /// <summary>
    /// <see cref="EcsQuery"/> 上的并行/同步调度扩展。
    /// 提供 <see cref="ScheduleParallel"/> 和 <see cref="Run"/> 便捷方法。
    /// </summary>
    public static class EcsJobChunkExtensions
    {
        /// <summary>
        /// 对 query 匹配的每个 Chunk 并行 Schedule 一个用户 Job。
        /// 内部通过 <see cref="JobChunkWrapper{T}"/> 将 IEcsJobChunk 转换为 IJobParallelFor。
        /// </summary>
        /// <typeparam name="T">用户 Job 类型。</typeparam>
        /// <param name="query">查询对象（会调用 GatherChunks 刷新）。</param>
        /// <param name="jobData">用户 Job 实例。</param>
        /// <param name="world">所属 EcsWorld。</param>
        /// <param name="dependency">前置 JobHandle。</param>
        /// <returns>合并后的 JobHandle。</returns>
        public unsafe static JobHandle ScheduleParallel<T>(
            this ref EcsQuery query,
            T jobData,
            EcsWorld world,
            JobHandle dependency = default)
            where T : struct, IEcsJobChunk
        {
            query.GatherChunks(world);
            int chunkCount = query.ChunkCount;
            if (chunkCount == 0) return dependency;
            var wrapper = new JobChunkWrapper<T>
            {
                UserJob = jobData,
                ChunkInfos = query.GatheredChunksPtr,
            };
            return wrapper.Schedule(chunkCount, 1, dependency);
        }

        /// <summary>
        /// 主线程同步遍历：对 query 匹配的每个 Chunk 依次调用 <see cref="IEcsJobChunk.Execute"/>。
        /// </summary>
        public static unsafe void Run<T>(
            this ref EcsQuery query,
            T jobData,
            EcsWorld world)
            where T : struct, IEcsJobChunk
        {
            query.GatherChunks(world);
            var infos = query.GatheredChunksPtr;
            int count = query.ChunkCount;
            for (int i = 0; i < count; i++)
            {
                jobData.Execute(in infos[i], i);
            }
        }

        /// <summary>
        /// 内部 wrapper：将 IEcsJobChunk 转换为 IJobParallelFor 以便 Burst 调度。
        /// </summary>
        [BurstCompile]
        internal unsafe struct JobChunkWrapper<T> : IJobParallelFor where T : struct, IEcsJobChunk
        {
            /// <summary>用户 Job 实例（按值传递）。</summary>
            public T UserJob;

            /// <summary>GatheredChunkInfo 数组原始指针。</summary>
            [NativeDisableUnsafePtrRestriction]
            public GatheredChunkInfo* ChunkInfos;

            /// <summary>
            /// 每个 Chunk 一个并行 index。
            /// </summary>
            public void Execute(int index)
            {
                UserJob.Execute(in ChunkInfos[index], index);
            }
        }
    }
}
