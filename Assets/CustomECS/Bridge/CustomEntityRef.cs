using System.Runtime.CompilerServices;
using Unity.Entities;

namespace CustomECS.Bridge
{
    /// <summary>
    /// Unity DOTS 侧的反向引用组件：附加在由桥接创建的 Unity Entity 上，
    /// 存储对应 Custom ECS 实体的 <see cref="EcsEntity.Packed"/> 值，用于反向查找。
    /// 由 <see cref="EcsBridge.Link"/> 自动添加，不建议手动设置。
    /// </summary>
    public struct CustomEntityRef : IComponentData
    {
        /// <summary>Custom ECS 实体的 Packed 值（24-bit Index + 8-bit Version）。</summary>
        public int CustomEntityPacked;

        /// <summary>
        /// 从 Packed 值重建 <see cref="EcsEntity"/> 句柄。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EcsEntity ToEcsEntity()
        {
            int index = CustomEntityPacked & 0x00FFFFFF;
            int version = (int)((uint)CustomEntityPacked >> 24) & 0xFF;
            return new EcsEntity(index, version);
        }

        /// <summary>
        /// 从 <see cref="EcsEntity"/> 创建 <see cref="CustomEntityRef"/>。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CustomEntityRef FromEcsEntity(EcsEntity entity)
        {
            return new CustomEntityRef { CustomEntityPacked = entity.Packed };
        }
    }
}
