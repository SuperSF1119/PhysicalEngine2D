using System.Runtime.CompilerServices;
using Unity.Entities;

namespace CustomECS.Bridge
{
    /// <summary>
    /// Custom ECS 侧的链接组件：标记此实体已桥接到 Unity DOTS，并存储对应的 Unity Entity 句柄。
    /// 存储为两个 int 而非直接存 <see cref="Entity"/>，避免核心 CustomECS 程序集依赖 Unity.Entities。
    /// 由 <see cref="EcsBridge.Link"/> 自动添加，不建议手动设置。
    /// </summary>
    public struct UnityEntityLink : IEcsComponent
    {
        /// <summary>Unity Entity 的 Index（对应 <see cref="Entity.Index"/>）。</summary>
        public int UnityIndex;

        /// <summary>Unity Entity 的 Version（对应 <see cref="Entity.Version"/>）。</summary>
        public int UnityVersion;
    }

    /// <summary>
    /// <see cref="UnityEntityLink"/> 与 <see cref="Entity"/> 之间的转换扩展方法。
    /// </summary>
    public static class UnityEntityLinkExtensions
    {
        /// <summary>
        /// 将 <see cref="UnityEntityLink"/> 转换为 Unity <see cref="Entity"/> 句柄。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Entity ToUnityEntity(this UnityEntityLink link)
        {
            return new Entity { Index = link.UnityIndex, Version = link.UnityVersion };
        }

        /// <summary>
        /// 从 Unity <see cref="Entity"/> 创建 <see cref="UnityEntityLink"/>。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnityEntityLink ToLink(this Entity entity)
        {
            return new UnityEntityLink
            {
                UnityIndex = entity.Index,
                UnityVersion = entity.Version
            };
        }
    }
}
