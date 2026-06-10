using Unity.Jobs;

namespace CustomECS
{
    /// <summary>
    /// ECS 系统接口。每个系统实现 Schedule 方法，返回它调度出去的 JobHandle 供 GroupDelay 合并。
    /// </summary>
    public interface IEcsSystem
    {
        /// <summary>
        /// 由 <see cref="EcsSystemGroup"/> 在每帧调用一次。
        /// </summary>
        /// <param name="world">所属 EcsWorld。</param>
        /// <param name="dependency">前置 JobHandle。</param>
        /// <returns>系统新生成的合并 JobHandle。</returns>
        JobHandle Schedule(EcsWorld world, JobHandle dependency);

        /// <summary>
        /// 系统初始化（在 Group 注册时调用一次）。
        /// </summary>
        void OnCreate(EcsWorld world);

        /// <summary>
        /// 系统销毁（在 Group 移除或 World 销毁时调用）。
        /// </summary>
        void OnDestroy(EcsWorld world);
    }
}
