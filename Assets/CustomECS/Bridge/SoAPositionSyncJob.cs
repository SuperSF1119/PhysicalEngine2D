using Unity.Burst;
using Unity.Mathematics;
using Unity.Transforms;

namespace CustomECS.Bridge
{
    /// <summary>
    /// Burst 编译的逐 Chunk Transform 同步工具。
    /// 使用 [BurstCompile] 静态方法替代 IJob.Schedule().Complete()，
    /// 消除 Job 调度开销和 NativeArray 中间分配。
    ///
    /// 调用方式：PoolSync() 遍历每个 Custom ECS Chunk，直接调用
    /// <see cref="GatherChunkTransforms"/> 将 SoA 位置/旋转列写入
    /// _syncBuffer 的对应区段。
    ///
    /// 无分支设计：死实体通过 alive 乘法将位置置为远处 (99999,99999,99999)、
    /// 旋转归零（identity），Burst 对 sin/cos 内联优化保持高吞吐。
    /// </summary>
    [BurstCompile]
    public static unsafe class ChunkSyncBurst
    {
        /// <summary>
        /// 对单个 Custom ECS Chunk 执行无分支的 Transform 收集。
        /// 从 SoA 位置/旋转列读取数据，乘以 alive 掩码后写入输出缓冲区。
        /// 死实体自动被置于 (99999, 99999, 99999) 隐藏。
        /// </summary>
        /// <param name="posX">Position.x SoA 列指针。</param>
        /// <param name="posY">Position.y SoA 列指针。</param>
        /// <param name="posZ">Position.z SoA 列指针。</param>
        /// <param name="rotX">Rotation.rx SoA 列指针（null 表示无旋转，使用 identity）。</param>
        /// <param name="rotY">Rotation.ry SoA 列指针。</param>
        /// <param name="rotZ">Rotation.rz SoA 列指针。</param>
        /// <param name="aliveMask">Chunk 的 AliveMask 指针（ulong[]）。</param>
        /// <param name="count">该 Chunk 需处理的槽位数（HighWaterMark）。</param>
        /// <param name="output">输出 LocalTransform 数组的目标指针（已偏移到正确位置）。</param>
        [BurstCompile]
        public static void GatherChunkTransforms(
            float* posX, float* posY, float* posZ,
            float* rotX, float* rotY, float* rotZ,
            ulong* aliveMask,
            int count,
            LocalTransform* output)
        {
            bool hasRot = rotX != null;

            for (int i = 0; i < count; i++)
            {
                long a = (long)((aliveMask[i >> 6] >> (i & 63)) & 1UL);
                float af = a;
                float dead = 99999f * (1 - af);

                var pos = new float3(
                    posX[i] * af + dead,
                    posY[i] * af + dead,
                    posZ[i] * af + dead);

                var rot = hasRot
                    ? quaternion.EulerXYZ(rotX[i] * af, rotY[i] * af, rotZ[i] * af)
                    : quaternion.identity;

                output[i] = new LocalTransform
                {
                    Position = pos,
                    Rotation = rot,
                    Scale = 1f
                };
            }
        }
    }
}
