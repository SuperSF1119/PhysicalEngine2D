using System;
using Unity.Collections;
using Unity.Entities;

namespace CustomECS.Bridge
{
    /// <summary>
    /// 组件同步处理器接口：定义如何将 Custom ECS 组件数据推送到 Unity DOTS Entity 上。
    /// 每个实现负责一对 Custom → Unity 组件类型的同步逻辑。
    /// 由 <see cref="EcsBridge.RegisterSync{TCustom,TDots}"/> 创建并注册到桥接管理器中，
    /// 在每帧 <see cref="EcsBridge.SyncAll"/> 时被统一调度。
    /// </summary>
    public interface IComponentSyncHandler : IDisposable
    {
        /// <summary>
        /// 执行同步：遍历所有拥有源组件 + <see cref="UnityEntityLink"/> 的 Custom ECS 实体，
        /// 将转换后的数据写入对应的 Unity DOTS Entity。
        /// </summary>
        /// <param name="customWorld">Custom ECS 世界（数据源）。</param>
        /// <param name="em">Unity DOTS EntityManager（写入目标）。</param>
        /// <param name="entityMap">Custom Entity Packed → Unity Entity 映射表。</param>
        void Sync(EcsWorld customWorld, EntityManager em,
                  NativeHashMap<int, Entity> entityMap);
    }

    /// <summary>
    /// 泛型组件同步处理器：将 Custom ECS 的 <typeparamref name="TCustom"/> 组件
    /// 通过用户提供的转换委托转换为 Unity DOTS 的 <typeparamref name="TDots"/> 组件。
    ///
    /// 遍历策略：逐 Archetype → 逐 Chunk（SoA 顺序读），正确处理不同 Archetype 间的偏移差异。
    /// 在每个 Archetype 入口获取一次 <typeparamref name="TCustom"/> 和 <see cref="UnityEntityLink"/>
    /// 的 Chunk 内偏移，然后对所有 Chunk 进行缓存友好的线性扫描。
    /// </summary>
    /// <typeparam name="TCustom">Custom ECS 源组件类型（必须为 unmanaged + IEcsComponent）。</typeparam>
    /// <typeparam name="TDots">Unity DOTS 目标组件类型（必须为 unmanaged + IComponentData）。</typeparam>
    public unsafe class ComponentSync<TCustom, TDots> : IComponentSyncHandler
        where TCustom : unmanaged, IEcsComponent
        where TDots : unmanaged, IComponentData
    {
        private readonly Func<TCustom, TDots> _converter;
        private readonly int _customBitIndex;
        private readonly int _linkBitIndex;

        /// <summary>
        /// 构造函数。缓存组件类型的 BitIndex，用于 Archetype 签名匹配和偏移查找。
        /// </summary>
        /// <param name="converter">将 Custom 组件转换为 Unity DOTS 组件的委托。</param>
        public ComponentSync(Func<TCustom, TDots> converter)
        {
            _converter = converter ?? throw new ArgumentNullException(nameof(converter));
            _customBitIndex = EcsComponentType<TCustom>.BitIndex;
            _linkBitIndex = EcsComponentType<UnityEntityLink>.BitIndex;
        }

        /// <summary>
        /// 遍历所有匹配的 Archetype 和 Chunk，对每个存活实体执行组件同步。
        ///
        /// 流程：
        ///   1. 遍历 World 中所有 Archetype
        ///   2. 跳过不含 TCustom 或 UnityEntityLink 的 Archetype
        ///   3. 获取当前 Archetype 的组件偏移（每个 Archetype 可能不同）
        ///   4. 逐 Chunk 线性扫描，利用 AliveMask 跳过死实体
        ///   5. 通过 entityMap 查找 Unity Entity，调用 converter 转换并写入
        /// </summary>
        /// <summary>
        /// 遍历所有匹配的 Archetype 和 Chunk，对每个存活实体执行组件同步。
        /// 支持 AoS 和 SoA 两种布局：SoA 时使用 FieldMeta + gather 读取完整结构体。
        /// </summary>
        public void Sync(EcsWorld customWorld, EntityManager em,
                         NativeHashMap<int, Entity> entityMap)
        {
            int fc = FieldMeta.FieldCounts[_customBitIndex];
            int[] fSizes = fc > 0 ? FieldMeta.FieldSizes[_customBitIndex] : null;
            int[] structOff = fc > 0 ? FieldMeta.FieldOffsetsInStruct[_customBitIndex] : null;

            for (int ai = 0; ai < customWorld.ArchetypeCount; ai++)
            {
                Archetype* arch = customWorld.GetArchetype(ai);

                if (!arch->Signature.Has(_customBitIndex) ||
                    !arch->Signature.Has(_linkBitIndex))
                    continue;

                int linkOffset = arch->GetComponentOffset(_linkBitIndex);
                if (linkOffset < 0) continue;

                int customLocalIdx = arch->GetComponentLocalIndex(_customBitIndex);
                if (customLocalIdx < 0) continue;

                for (int ci = 0; ci < arch->ChunkCount; ci++)
                {
                    int alive = arch->SlotAllocator.GetAliveCount(ci);
                    if (alive == 0) continue;

                    var chunk = arch->GetChunk(ci);
                    int hwm = arch->SlotAllocator.GetHighWaterMark(ci);

                    var links = (UnityEntityLink*)(chunk.Buffer + linkOffset);
                    ulong* mask = chunk.GetAliveMask();

                    if (fc <= 0)
                    {
                        int customOffset = arch->ComponentOffsets[customLocalIdx];
                        var customs = (TCustom*)(chunk.Buffer + customOffset);
                        for (int i = 0; i < hwm; i++)
                        {
                            if (AliveMaskUtil.IsAliveInt(mask, i) == 0) continue;
                            Entity unityEntity = links[i].ToUnityEntity();
                            if (unityEntity.Index <= 0 || !em.Exists(unityEntity)) continue;
                            em.SetComponentData(unityEntity, _converter(customs[i]));
                        }
                    }
                    else
                    {
                        int startFld = arch->FieldStartIndices[customLocalIdx];
                        for (int i = 0; i < hwm; i++)
                        {
                            if (AliveMaskUtil.IsAliveInt(mask, i) == 0) continue;
                            Entity unityEntity = links[i].ToUnityEntity();
                            if (unityEntity.Index <= 0 || !em.Exists(unityEntity)) continue;

                            TCustom val = default;
                            byte* dst = (byte*)&val;
                            for (int f = 0; f < fc; f++)
                            {
                                int fSz = fSizes[f];
                                byte* src = chunk.Buffer + arch->FieldOffsets[startFld + f] + i * fSz;
                                Unity.Collections.LowLevel.Unsafe.UnsafeUtility.MemCpy(
                                    dst + structOff[f], src, fSz);
                            }
                            em.SetComponentData(unityEntity, _converter(val));
                        }
                    }
                }
            }
        }

        /// <summary>
        /// 释放资源（当前实现无需释放，保留接口兼容性）。
        /// </summary>
        public void Dispose() { }
    }
}
