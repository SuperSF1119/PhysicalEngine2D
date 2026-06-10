using System.Collections.Generic;
using Unity.Jobs;

namespace CustomECS
{
    /// <summary>
    /// 系统组：按添加顺序依次 Schedule，每个系统接收前一个系统的 JobHandle 作为依赖。
    /// 可在所有系统 Schedule 完成后执行 CommandBuffer 回放（同步点）。
    /// </summary>
    public class EcsSystemGroup
    {
        private readonly List<IEcsSystem> _systems = new List<IEcsSystem>();
        private readonly EcsWorld _world;

        /// <summary>
        /// 所属 EcsWorld。
        /// </summary>
        public EcsWorld World => _world;

        /// <summary>
        /// 当前已注册系统数。
        /// </summary>
        public int SystemCount => _systems.Count;

        /// <summary>
        /// 构造 SystemGroup，绑定 EcsWorld。
        /// </summary>
        public EcsSystemGroup(EcsWorld world)
        {
            _world = world;
        }

        /// <summary>
        /// 添加系统（自动调用 <see cref="IEcsSystem.OnCreate"/>）。
        /// </summary>
        public void Add(IEcsSystem system)
        {
            system.OnCreate(_world);
            _systems.Add(system);
        }

        /// <summary>
        /// 移除系统（自动调用 <see cref="IEcsSystem.OnDestroy"/>）。
        /// </summary>
        public bool Remove(IEcsSystem system)
        {
            int idx = _systems.IndexOf(system);
            if (idx < 0) return false;
            _systems[idx].OnDestroy(_world);
            _systems.RemoveAt(idx);
            return true;
        }

        /// <summary>
        /// 执行一帧：按顺序 Schedule 所有系统，随后 Complete + 回放 CommandBuffer。
        /// </summary>
        /// <param name="initialDependency">初始 JobHandle 依赖。</param>
        /// <returns>合并后的 JobHandle（Update 内部已 Complete）。</returns>
        public JobHandle Update(JobHandle initialDependency = default)
        {
            JobHandle deps = initialDependency;
            for (int i = 0; i < _systems.Count; i++)
            {
                deps = _systems[i].Schedule(_world, deps);
            }
            deps.Complete();
            _world.PlaybackAllCommandBuffers();
            return deps;
        }

        /// <summary>
        /// 销毁所有系统。
        /// </summary>
        public void Dispose()
        {
            for (int i = _systems.Count - 1; i >= 0; i--)
            {
                _systems[i].OnDestroy(_world);
            }
            _systems.Clear();
        }
    }
}
