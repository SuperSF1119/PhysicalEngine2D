using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;
using Unity.Transforms;

namespace CustomECS.Bridge
{
    /// <summary>
    /// Pool Sync 用的空 Tag 组件：标记预分配的 Unity Entity 池，
    /// 用于 EntityQuery 精确匹配池中所有实体。
    /// </summary>
    public struct PoolTag : IComponentData { }

    /// <summary>
    /// 描述单个 Custom ECS Chunk 的 SoA 列指针和存活掩码。
    /// 完全 blittable，可安全传入 Burst Job。
    /// 由 MonoBehaviour 每帧填充，ISystem 的 GatherTransformsJob 读取。
    /// </summary>
    public unsafe struct ChunkSyncDescriptor
    {
        /// <summary>Position.x SoA 列指针。</summary>
        [NativeDisableUnsafePtrRestriction] public float* PosX;
        /// <summary>Position.y SoA 列指针。</summary>
        [NativeDisableUnsafePtrRestriction] public float* PosY;
        /// <summary>Position.z SoA 列指针。</summary>
        [NativeDisableUnsafePtrRestriction] public float* PosZ;
        /// <summary>Rotation.rx SoA 列指针（null 表示无旋转组件）。</summary>
        [NativeDisableUnsafePtrRestriction] public float* RotX;
        /// <summary>Rotation.ry SoA 列指针。</summary>
        [NativeDisableUnsafePtrRestriction] public float* RotY;
        /// <summary>Rotation.rz SoA 列指针。</summary>
        [NativeDisableUnsafePtrRestriction] public float* RotZ;
        /// <summary>AliveMask 起始指针（ulong[]）。</summary>
        [NativeDisableUnsafePtrRestriction] public ulong* AliveMask;
        /// <summary>该 Chunk 需处理的槽位数（HighWaterMark）。</summary>
        public int Count;
        /// <summary>在 SyncBuffer 中的起始偏移索引。</summary>
        public int StartOutput;
    }

    /// <summary>
    /// 每帧由 MonoBehaviour 填充、PoolSyncSystem 读取的共享帧数据。
    /// 包含 Custom ECS 的 chunk 描述符指针、SimJob 依赖句柄、
    /// 以及用于写入 LocalTransform 的中间缓冲区指针。
    ///
    /// 生命周期保证：
    ///  - Descriptors 和 SyncBuffer 由 MonoBehaviour 以 Persistent 方式分配
    ///  - MonoBehaviour.Update() 在 ISystem.OnUpdate() 之前执行
    ///  - 所有指针在帧内有效
    /// </summary>
    public unsafe struct SyncFrameData
    {
        /// <summary>ChunkSyncDescriptor 数组起始指针（由 MonoBehaviour 分配）。</summary>
        [NativeDisableUnsafePtrRestriction] public ChunkSyncDescriptor* Descriptors;
        /// <summary>当前帧有效的 descriptor 数量。</summary>
        public int DescriptorCount;
        /// <summary>Pool 总大小（Unity Entity 池容量）。</summary>
        public int PoolSize;
        /// <summary>Custom ECS 模拟 Job 的句柄（ISystem 作为前置依赖）。</summary>
        public JobHandle SimJobHandle;
        /// <summary>LocalTransform 中间缓冲区指针（由 MonoBehaviour 分配）。</summary>
        [NativeDisableUnsafePtrRestriction] public LocalTransform* SyncBuffer;
        /// <summary>SyncBuffer 的长度。</summary>
        public int SyncBufferLength;
        /// <summary>是否有效（Custom ECS World 已初始化且 Pool 已创建）。</summary>
        public bool IsValid;
    }

    /// <summary>
    /// SharedStatic 单例：MonoBehaviour 和 PoolSyncSystem 之间共享帧数据的桥梁。
    /// MonoBehaviour.Update() 填写 SyncFrameData，PoolSyncSystem.OnUpdate() 读取并调度同步 Job。
    /// SharedStatic 是线程安全的全局存储，Burst/ISystem 均可访问。
    ///
    /// 使用 struct 而非 static class，因为 SharedStatic.GetOrCreate 的类型参数不接受 static class。
    /// </summary>
    public struct SyncShared
    {
        /// <summary>当前帧的同步数据。</summary>
        public static readonly SharedStatic<SyncFrameData> FrameData =
            SharedStatic<SyncFrameData>.GetOrCreate<SyncShared>();
    }
}
