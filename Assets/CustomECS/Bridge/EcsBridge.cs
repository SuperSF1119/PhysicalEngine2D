using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;

namespace CustomECS.Bridge
{
    /// <summary>
    /// Custom ECS ↔ Unity DOTS 桥接管理器：维护两套 ECS 世界之间的实体映射，
    /// 并在每帧调用注册的 <see cref="IComponentSyncHandler"/> 将 Custom ECS 数据推送到 Unity DOTS。
    ///
    /// 核心职责：
    ///   1. 实体映射管理（NativeHashMap 双向索引）
    ///   2. 链接/取消链接 API（Link / LinkWithPrefab / Unlink）
    ///   3. 生命周期同步（自动清理死实体对应的 Unity Entity）
    ///   4. 组件同步调度（调用所有注册的 SyncHandler）
    ///
    /// 使用流程：
    ///   var bridge = new EcsBridge(customWorld, World.DefaultGameObjectInjectionWorld);
    ///   bridge.RegisterSync&lt;MyPos, LocalTransform&gt;(converter);
    ///   // 每帧：
    ///   bridge.SyncAll();
    ///
    /// 线程安全：所有方法均应在主线程调用。
    /// </summary>
    public unsafe class EcsBridge : IDisposable
    {
        private readonly EcsWorld _customWorld;
        private readonly World _unityWorld;

        /// <summary>Custom Entity Packed → Unity Entity 的映射表。</summary>
        private NativeHashMap<int, Entity> _customToUnity;

        /// <summary>Unity Entity Index → Custom Entity Packed 的反向映射表。</summary>
        private NativeHashMap<int, int> _unityToCustom;

        /// <summary>已注册的同步处理器列表。</summary>
        private readonly List<IComponentSyncHandler> _syncHandlers;

        /// <summary>用于批量清理的临时死实体列表（避免每帧 GC）。</summary>
        private NativeList<int> _deadKeys;

        private bool _disposed;

        /// <summary>当前已链接的实体对数量。</summary>
        public int LinkedCount => _customToUnity.Count;

        /// <summary>Custom ECS 世界引用。</summary>
        public EcsWorld CustomWorld => _customWorld;

        /// <summary>Unity DOTS 世界引用。</summary>
        public World UnityWorld => _unityWorld;

        // ═══════════════════════════════════════════════════════════════
        //  构造 / 销毁
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建桥接管理器。
        /// </summary>
        /// <param name="customWorld">Custom ECS 世界（数据源）。</param>
        /// <param name="unityWorld">Unity DOTS 世界（写入目标）。</param>
        /// <param name="initialCapacity">映射表初始容量（建议设为预期最大链接实体数）。</param>
        public EcsBridge(EcsWorld customWorld, World unityWorld, int initialCapacity = 4096)
        {
            _customWorld = customWorld ?? throw new ArgumentNullException(nameof(customWorld));
            _unityWorld = unityWorld ?? throw new ArgumentNullException(nameof(unityWorld));

            _customToUnity = new NativeHashMap<int, Entity>(initialCapacity, Allocator.Persistent);
            _unityToCustom = new NativeHashMap<int, int>(initialCapacity, Allocator.Persistent);
            _syncHandlers = new List<IComponentSyncHandler>();
            _deadKeys = new NativeList<int>(256, Allocator.Persistent);
        }

        /// <summary>
        /// 释放所有原生资源和注册的同步处理器。
        /// 不会销毁 Custom/Unity World 本身（由外部管理生命周期）。
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            for (int i = 0; i < _syncHandlers.Count; i++)
                _syncHandlers[i].Dispose();
            _syncHandlers.Clear();

            if (_customToUnity.IsCreated) _customToUnity.Dispose();
            if (_unityToCustom.IsCreated) _unityToCustom.Dispose();
            if (_deadKeys.IsCreated) _deadKeys.Dispose();
        }

        // ═══════════════════════════════════════════════════════════════
        //  同步处理器注册
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 注册一对 Custom → Unity 组件的同步规则。
        /// 每帧 <see cref="SyncAll"/> 时，对所有拥有 <typeparamref name="TCustom"/> + <see cref="UnityEntityLink"/>
        /// 的 Custom Entity，自动调用 <paramref name="converter"/> 转换并写入 Unity Entity 的 <typeparamref name="TDots"/>。
        /// </summary>
        /// <typeparam name="TCustom">Custom ECS 源组件。</typeparam>
        /// <typeparam name="TDots">Unity DOTS 目标组件。</typeparam>
        /// <param name="converter">转换委托：Custom → Unity 组件。</param>
        public void RegisterSync<TCustom, TDots>(Func<TCustom, TDots> converter)
            where TCustom : unmanaged, IEcsComponent
            where TDots : unmanaged, IComponentData
        {
            _syncHandlers.Add(new ComponentSync<TCustom, TDots>(converter));
        }

        /// <summary>
        /// 注册自定义的同步处理器（用于需要复杂转换逻辑的场景）。
        /// </summary>
        /// <param name="handler">实现了 <see cref="IComponentSyncHandler"/> 的自定义处理器。</param>
        public void RegisterSyncHandler(IComponentSyncHandler handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            _syncHandlers.Add(handler);
        }

        // ═══════════════════════════════════════════════════════════════
        //  实体链接 / 取消链接
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 为 Custom ECS 实体创建对应的 Unity DOTS Entity 并建立双向链接。
        /// - Custom 侧：添加 <see cref="UnityEntityLink"/> 组件
        /// - Unity 侧：创建空 Entity 并添加 <see cref="CustomEntityRef"/> 组件
        /// - 映射表：双向注册
        ///
        /// 调用方需要自行向返回的 Unity Entity 添加渲染组件（Mesh、Material 等）。
        /// </summary>
        /// <param name="customEntity">要链接的 Custom ECS 实体（必须存活）。</param>
        /// <returns>创建的 Unity DOTS Entity。</returns>
        /// <exception cref="InvalidOperationException">实体不存活或已被链接。</exception>
        public Entity Link(EcsEntity customEntity)
        {
            ValidateLinkPreconditions(customEntity);

            EntityManager em = _unityWorld.EntityManager;
            Entity unityEntity = em.CreateEntity(
                ComponentType.ReadWrite<CustomEntityRef>());

            em.SetComponentData(unityEntity, CustomEntityRef.FromEcsEntity(customEntity));
            EstablishLink(customEntity, unityEntity);

            return unityEntity;
        }

        /// <summary>
        /// 使用 Unity Prefab Entity 为 Custom ECS 实体创建 Unity 对应体。
        /// Prefab 上的所有组件（Mesh、Material、LocalTransform 等）会被复制到新实例。
        /// 额外添加 <see cref="CustomEntityRef"/> 并建立双向链接。
        /// </summary>
        /// <param name="customEntity">要链接的 Custom ECS 实体。</param>
        /// <param name="prefab">Unity DOTS Prefab Entity（需提前创建好渲染组件）。</param>
        /// <returns>实例化的 Unity DOTS Entity。</returns>
        public Entity LinkWithPrefab(EcsEntity customEntity, Entity prefab)
        {
            ValidateLinkPreconditions(customEntity);

            EntityManager em = _unityWorld.EntityManager;
            Entity unityEntity = em.Instantiate(prefab);

            if (!em.HasComponent<CustomEntityRef>(unityEntity))
                em.AddComponent<CustomEntityRef>(unityEntity);

            em.SetComponentData(unityEntity, CustomEntityRef.FromEcsEntity(customEntity));
            EstablishLink(customEntity, unityEntity);

            return unityEntity;
        }

        /// <summary>
        /// 将已有的 Unity Entity 与 Custom ECS 实体手动链接。
        /// 不创建新的 Unity Entity，而是将现有的一对实体建立映射。
        /// Unity 侧需已拥有或将被添加 <see cref="CustomEntityRef"/>。
        /// </summary>
        /// <param name="customEntity">Custom ECS 实体。</param>
        /// <param name="unityEntity">已存在的 Unity Entity。</param>
        public void LinkExisting(EcsEntity customEntity, Entity unityEntity)
        {
            ValidateLinkPreconditions(customEntity);

            EntityManager em = _unityWorld.EntityManager;
            if (!em.HasComponent<CustomEntityRef>(unityEntity))
                em.AddComponent<CustomEntityRef>(unityEntity);

            em.SetComponentData(unityEntity, CustomEntityRef.FromEcsEntity(customEntity));
            EstablishLink(customEntity, unityEntity);
        }

        /// <summary>
        /// 解除指定 Custom ECS 实体的桥接：销毁对应的 Unity Entity，
        /// 移除 Custom 侧的 <see cref="UnityEntityLink"/>，清理映射。
        /// </summary>
        /// <param name="customEntity">要解除链接的 Custom ECS 实体。</param>
        /// <returns>是否成功解除（实体未被链接时返回 false）。</returns>
        public bool Unlink(EcsEntity customEntity)
        {
            if (!_customToUnity.TryGetValue(customEntity.Packed, out Entity unityEntity))
                return false;

            EntityManager em = _unityWorld.EntityManager;
            if (em.Exists(unityEntity))
                em.DestroyEntity(unityEntity);

            if (_customWorld.IsAlive(customEntity) &&
                _customWorld.HasComponent<UnityEntityLink>(customEntity))
            {
                _customWorld.RemoveComponent<UnityEntityLink>(customEntity);
            }

            _customToUnity.Remove(customEntity.Packed);
            _unityToCustom.Remove(unityEntity.Index);

            return true;
        }

        // ═══════════════════════════════════════════════════════════════
        //  查询
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 根据 Custom ECS 实体查找对应的 Unity DOTS Entity。
        /// </summary>
        /// <returns>对应的 Unity Entity；未找到时返回 Entity.Null。</returns>
        public Entity GetUnityEntity(EcsEntity customEntity)
        {
            return _customToUnity.TryGetValue(customEntity.Packed, out Entity e) ? e : Entity.Null;
        }

        /// <summary>
        /// 根据 Unity DOTS Entity 查找对应的 Custom ECS 实体。
        /// </summary>
        /// <returns>对应的 EcsEntity；未找到时返回 EcsEntity.Null。</returns>
        public EcsEntity GetCustomEntity(Entity unityEntity)
        {
            if (!_unityToCustom.TryGetValue(unityEntity.Index, out int packed))
                return EcsEntity.Null;

            int index = packed & 0x00FFFFFF;
            int version = (int)((uint)packed >> 24) & 0xFF;
            return new EcsEntity(index, version);
        }

        /// <summary>
        /// 检查指定 Custom ECS 实体是否已被桥接。
        /// </summary>
        public bool IsLinked(EcsEntity customEntity)
        {
            return _customToUnity.ContainsKey(customEntity.Packed);
        }

        // ═══════════════════════════════════════════════════════════════
        //  每帧同步
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 主同步入口（每帧调用一次，在 Custom ECS SystemGroup.Update() 之后）。
        ///
        /// 执行流程：
        ///   1. <see cref="CleanupDeadEntities"/> — 检测并清理已死亡的 Custom Entity 对应的 Unity Entity
        ///   2. 依次调用所有注册的 <see cref="IComponentSyncHandler.Sync"/> — 推送组件数据
        ///
        /// 必须在主线程调用，不可与 Custom ECS Job 或 Unity DOTS Job 并行。
        /// </summary>
        public void SyncAll()
        {
            if (_disposed) return;

            CleanupDeadEntities();

            EntityManager em = _unityWorld.EntityManager;
            for (int i = 0; i < _syncHandlers.Count; i++)
                _syncHandlers[i].Sync(_customWorld, em, _customToUnity);
        }

        /// <summary>
        /// 仅执行死实体清理，不触发组件同步。
        /// 适用于只需要维护映射一致性而不需要数据推送的场景。
        /// </summary>
        public void CleanupOnly()
        {
            if (_disposed) return;
            CleanupDeadEntities();
        }

        // ═══════════════════════════════════════════════════════════════
        //  批量操作
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 批量链接多个 Custom ECS 实体（共享同一个 Archetype Signature）。
        /// 为每个实体创建 Unity Entity 并建立链接。
        /// </summary>
        /// <param name="entities">Custom ECS 实体数组指针。</param>
        /// <param name="count">实体数量。</param>
        /// <param name="unityEntities">输出的 Unity Entity 数组（调用方负责分配，长度 ≥ count）。</param>
        public void LinkBatch(EcsEntity* entities, int count, Entity* unityEntities)
        {
            EntityManager em = _unityWorld.EntityManager;

            for (int i = 0; i < count; i++)
            {
                EcsEntity ce = entities[i];
                if (!_customWorld.IsAlive(ce) || _customToUnity.ContainsKey(ce.Packed))
                {
                    unityEntities[i] = Entity.Null;
                    continue;
                }

                Entity ue = em.CreateEntity(ComponentType.ReadWrite<CustomEntityRef>());
                em.SetComponentData(ue, CustomEntityRef.FromEcsEntity(ce));
                EstablishLink(ce, ue);
                unityEntities[i] = ue;
            }
        }

        /// <summary>
        /// 解除所有链接：销毁所有 Unity 对应体，移除所有 Custom 侧链接组件，清空映射。
        /// </summary>
        public void UnlinkAll()
        {
            EntityManager em = _unityWorld.EntityManager;

            var enumerator = _customToUnity.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var kv = enumerator.Current;
                if (em.Exists(kv.Value))
                    em.DestroyEntity(kv.Value);

                int index = kv.Key & 0x00FFFFFF;
                int version = (int)((uint)kv.Key >> 24) & 0xFF;
                EcsEntity ce = new EcsEntity(index, version);

                if (_customWorld.IsAlive(ce) &&
                    _customWorld.HasComponent<UnityEntityLink>(ce))
                {
                    _customWorld.RemoveComponent<UnityEntityLink>(ce);
                }
            }
            enumerator.Dispose();

            _customToUnity.Clear();
            _unityToCustom.Clear();
        }

        // ═══════════════════════════════════════════════════════════════
        //  内部方法
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 验证链接前置条件：实体必须存活且未被链接。
        /// </summary>
        private void ValidateLinkPreconditions(EcsEntity customEntity)
        {
            if (!_customWorld.IsAlive(customEntity))
                throw new InvalidOperationException(
                    $"Cannot link dead entity {customEntity}");

            if (_customToUnity.ContainsKey(customEntity.Packed))
                throw new InvalidOperationException(
                    $"Entity {customEntity} is already linked");
        }

        /// <summary>
        /// 建立双向链接：Custom 侧添加 UnityEntityLink，映射表双向注册。
        /// </summary>
        private void EstablishLink(EcsEntity customEntity, Entity unityEntity)
        {
            _customWorld.AddComponent(customEntity, unityEntity.ToLink());

            _customToUnity[customEntity.Packed] = unityEntity;
            _unityToCustom[unityEntity.Index] = customEntity.Packed;
        }

        /// <summary>
        /// 检测所有映射中的 Custom Entity 是否仍然存活。
        /// 死实体对应的 Unity Entity 被销毁，映射被清理。
        /// 使用临时 NativeList 收集死实体 key，避免遍历时修改集合。
        /// </summary>
        private void CleanupDeadEntities()
        {
            _deadKeys.Clear();
            EntityManager em = _unityWorld.EntityManager;

            var enumerator = _customToUnity.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var kv = enumerator.Current;
                int packed = kv.Key;
                int index = packed & 0x00FFFFFF;
                int version = (int)((uint)packed >> 24) & 0xFF;
                EcsEntity ce = new EcsEntity(index, version);

                if (!_customWorld.IsAlive(ce))
                    _deadKeys.Add(packed);
            }
            enumerator.Dispose();

            for (int i = 0; i < _deadKeys.Length; i++)
            {
                int packed = _deadKeys[i];
                if (_customToUnity.TryGetValue(packed, out Entity ue))
                {
                    if (em.Exists(ue))
                        em.DestroyEntity(ue);
                    _unityToCustom.Remove(ue.Index);
                }
                _customToUnity.Remove(packed);
            }
        }
    }
}
