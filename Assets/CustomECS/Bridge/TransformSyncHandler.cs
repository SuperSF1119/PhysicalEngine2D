using System;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CustomECS.Bridge
{
    /// <summary>
    /// 内置 Transform 同步工具：提供常用的 Custom ECS 组件 → Unity DOTS LocalTransform 注册快捷方法。
    ///
    /// 典型用法：
    ///   bridge.RegisterPositionSync&lt;GamePosition&gt;(p =&gt; new float3(p.x, p.y, p.z));
    ///   bridge.RegisterTransformSync&lt;GamePosition, GameRotation&gt;(
    ///       p =&gt; new float3(p.x, p.y, p.z),
    ///       r =&gt; r.Value);
    /// </summary>
    public static class TransformSyncExtensions
    {
        /// <summary>
        /// 注册仅位置同步：每帧将 Custom ECS 的 <typeparamref name="TPos"/> 组件
        /// 转换为 Unity <see cref="LocalTransform"/>（旋转=Identity, 缩放=1）。
        /// </summary>
        /// <typeparam name="TPos">Custom ECS 的位置组件类型。</typeparam>
        /// <param name="bridge">桥接管理器。</param>
        /// <param name="positionExtractor">从位置组件提取 float3 的委托。</param>
        public static void RegisterPositionSync<TPos>(
            this EcsBridge bridge,
            Func<TPos, float3> positionExtractor)
            where TPos : unmanaged, IEcsComponent
        {
            bridge.RegisterSync<TPos, LocalTransform>(
                custom => LocalTransform.FromPosition(positionExtractor(custom)));
        }

        /// <summary>
        /// 注册位置 + 旋转同步：每帧将 Custom ECS 的位置组件转换为带旋转的 <see cref="LocalTransform"/>。
        /// 需要源实体同时拥有 <typeparamref name="TPos"/> 和 <see cref="UnityEntityLink"/> 组件。
        ///
        /// 注意：此方法仅同步位置，旋转需要通过额外的 <see cref="RegisterRotationSync{TRot}"/> 或
        /// 自定义 <see cref="IComponentSyncHandler"/> 实现。
        /// </summary>
        /// <typeparam name="TPos">Custom ECS 的位置组件类型。</typeparam>
        /// <param name="bridge">桥接管理器。</param>
        /// <param name="positionExtractor">从位置组件提取 float3 的委托。</param>
        /// <param name="scale">统一缩放值（默认 1.0）。</param>
        public static void RegisterPositionSync<TPos>(
            this EcsBridge bridge,
            Func<TPos, float3> positionExtractor,
            float scale)
            where TPos : unmanaged, IEcsComponent
        {
            bridge.RegisterSync<TPos, LocalTransform>(
                custom => new LocalTransform
                {
                    Position = positionExtractor(custom),
                    Rotation = quaternion.identity,
                    Scale = scale
                });
        }

        /// <summary>
        /// 注册完整 Transform 同步：每帧将 Custom ECS 组件转换为完整的 <see cref="LocalTransform"/>
        /// （位置 + 旋转 + 缩放）。
        /// 适用于单个组件同时包含 Position/Rotation/Scale 的情况。
        /// </summary>
        /// <typeparam name="TTransform">Custom ECS 的完整 Transform 组件类型。</typeparam>
        /// <param name="bridge">桥接管理器。</param>
        /// <param name="converter">完整转换委托：Custom 组件 → LocalTransform。</param>
        public static void RegisterFullTransformSync<TTransform>(
            this EcsBridge bridge,
            Func<TTransform, LocalTransform> converter)
            where TTransform : unmanaged, IEcsComponent
        {
            bridge.RegisterSync<TTransform, LocalTransform>(converter);
        }
    }

    /// <summary>
    /// 多组件 Transform 同步处理器：同时读取 Custom ECS 的位置和旋转组件，
    /// 合成为 Unity <see cref="LocalTransform"/> 写入 Unity Entity。
    ///
    /// 当位置和旋转分别存储在不同的 Custom ECS 组件中时使用此处理器。
    /// 遍历策略：逐 Archetype → 逐 Chunk，要求实体同时拥有 TPos + TRot + UnityEntityLink。
    /// </summary>
    /// <typeparam name="TPos">Custom ECS 位置组件类型。</typeparam>
    /// <typeparam name="TRot">Custom ECS 旋转组件类型。</typeparam>
    public unsafe class TransformCompositeSyncHandler<TPos, TRot> : IComponentSyncHandler
        where TPos : unmanaged, IEcsComponent
        where TRot : unmanaged, IEcsComponent
    {
        private readonly Func<TPos, float3> _posExtractor;
        private readonly Func<TRot, quaternion> _rotExtractor;
        private readonly float _scale;
        private readonly int _posBitIndex;
        private readonly int _rotBitIndex;
        private readonly int _linkBitIndex;

        /// <summary>
        /// 创建复合 Transform 同步处理器。
        /// </summary>
        /// <param name="posExtractor">位置组件 → float3 提取器。</param>
        /// <param name="rotExtractor">旋转组件 → quaternion 提取器。</param>
        /// <param name="scale">统一缩放值。</param>
        public TransformCompositeSyncHandler(
            Func<TPos, float3> posExtractor,
            Func<TRot, quaternion> rotExtractor,
            float scale = 1f)
        {
            _posExtractor = posExtractor;
            _rotExtractor = rotExtractor;
            _scale = scale;
            _posBitIndex = EcsComponentType<TPos>.BitIndex;
            _rotBitIndex = EcsComponentType<TRot>.BitIndex;
            _linkBitIndex = EcsComponentType<UnityEntityLink>.BitIndex;
        }

        /// <summary>
        /// 遍历所有同时拥有 TPos + TRot + UnityEntityLink 的 Archetype 和 Chunk，
        /// 读取位置和旋转数据，合成 LocalTransform 并写入 Unity Entity。
        /// </summary>
        /// <summary>
        /// 遍历所有匹配的 Archetype 和 Chunk，合成 LocalTransform 写入 Unity Entity。
        /// 支持 AoS 和 SoA 两种布局：SoA 时使用 FieldMeta + gather 读取完整结构体。
        /// </summary>
        public void Sync(EcsWorld customWorld, EntityManager em,
                         Unity.Collections.NativeHashMap<int, Entity> entityMap)
        {
            int posFc = FieldMeta.FieldCounts[_posBitIndex];
            int[] posFSizes = posFc > 0 ? FieldMeta.FieldSizes[_posBitIndex] : null;
            int[] posStructOff = posFc > 0 ? FieldMeta.FieldOffsetsInStruct[_posBitIndex] : null;

            int rotFc = FieldMeta.FieldCounts[_rotBitIndex];
            int[] rotFSizes = rotFc > 0 ? FieldMeta.FieldSizes[_rotBitIndex] : null;
            int[] rotStructOff = rotFc > 0 ? FieldMeta.FieldOffsetsInStruct[_rotBitIndex] : null;

            for (int ai = 0; ai < customWorld.ArchetypeCount; ai++)
            {
                Archetype* arch = customWorld.GetArchetype(ai);

                if (!arch->Signature.Has(_posBitIndex) ||
                    !arch->Signature.Has(_rotBitIndex) ||
                    !arch->Signature.Has(_linkBitIndex))
                    continue;

                int linkOffset = arch->GetComponentOffset(_linkBitIndex);
                if (linkOffset < 0) continue;

                int posLocalIdx = arch->GetComponentLocalIndex(_posBitIndex);
                int rotLocalIdx = arch->GetComponentLocalIndex(_rotBitIndex);
                if (posLocalIdx < 0 || rotLocalIdx < 0) continue;

                for (int ci = 0; ci < arch->ChunkCount; ci++)
                {
                    int alive = arch->SlotAllocator.GetAliveCount(ci);
                    if (alive == 0) continue;

                    var chunk = arch->GetChunk(ci);
                    int hwm = arch->SlotAllocator.GetHighWaterMark(ci);
                    var links = (UnityEntityLink*)(chunk.Buffer + linkOffset);
                    ulong* mask = chunk.GetAliveMask();

                    int posStartFld = arch->FieldStartIndices[posLocalIdx];
                    int rotStartFld = arch->FieldStartIndices[rotLocalIdx];

                    for (int i = 0; i < hwm; i++)
                    {
                        if (AliveMaskUtil.IsAliveInt(mask, i) == 0) continue;
                        Entity unityEntity = links[i].ToUnityEntity();
                        if (unityEntity.Index <= 0 || !em.Exists(unityEntity)) continue;

                        TPos posVal;
                        if (posFc <= 0)
                        {
                            posVal = ((TPos*)(chunk.Buffer + arch->ComponentOffsets[posLocalIdx]))[i];
                        }
                        else
                        {
                            posVal = default;
                            byte* pDst = (byte*)&posVal;
                            for (int f = 0; f < posFc; f++)
                            {
                                int fSz = posFSizes[f];
                                Unity.Collections.LowLevel.Unsafe.UnsafeUtility.MemCpy(
                                    pDst + posStructOff[f],
                                    chunk.Buffer + arch->FieldOffsets[posStartFld + f] + i * fSz,
                                    fSz);
                            }
                        }

                        TRot rotVal;
                        if (rotFc <= 0)
                        {
                            rotVal = ((TRot*)(chunk.Buffer + arch->ComponentOffsets[rotLocalIdx]))[i];
                        }
                        else
                        {
                            rotVal = default;
                            byte* rDst = (byte*)&rotVal;
                            for (int f = 0; f < rotFc; f++)
                            {
                                int fSz = rotFSizes[f];
                                Unity.Collections.LowLevel.Unsafe.UnsafeUtility.MemCpy(
                                    rDst + rotStructOff[f],
                                    chunk.Buffer + arch->FieldOffsets[rotStartFld + f] + i * fSz,
                                    fSz);
                            }
                        }

                        em.SetComponentData(unityEntity, new LocalTransform
                        {
                            Position = _posExtractor(posVal),
                            Rotation = _rotExtractor(rotVal),
                            Scale = _scale
                        });
                    }
                }
            }
        }

        /// <summary>
        /// 释放资源（当前无需释放）。
        /// </summary>
        public void Dispose() { }
    }

    /// <summary>
    /// <see cref="EcsBridge"/> 扩展：注册复合 Transform（分离位置 + 旋转组件）同步处理器。
    /// </summary>
    public static class TransformCompositeSyncExtensions
    {
        /// <summary>
        /// 注册分离组件的 Transform 同步：同时读取位置和旋转组件，合成 LocalTransform。
        /// </summary>
        /// <typeparam name="TPos">Custom ECS 位置组件。</typeparam>
        /// <typeparam name="TRot">Custom ECS 旋转组件。</typeparam>
        /// <param name="bridge">桥接管理器。</param>
        /// <param name="posExtractor">位置 → float3 转换。</param>
        /// <param name="rotExtractor">旋转 → quaternion 转换。</param>
        /// <param name="scale">统一缩放值（默认 1.0）。</param>
        public static void RegisterTransformSync<TPos, TRot>(
            this EcsBridge bridge,
            Func<TPos, float3> posExtractor,
            Func<TRot, quaternion> rotExtractor,
            float scale = 1f)
            where TPos : unmanaged, IEcsComponent
            where TRot : unmanaged, IEcsComponent
        {
            
            bridge.RegisterSyncHandler(
                new TransformCompositeSyncHandler<TPos, TRot>(posExtractor, rotExtractor, scale));
        }
    }
}
