using UnityEngine;
using Unity.Entities;

namespace CustomECS.Bridge
{
    /// <summary>
    /// 桥接驱动器 MonoBehaviour：将 Custom ECS 的帧更新和桥接同步整合到 Unity 主循环中。
    ///
    /// 典型挂载方式：创建空 GameObject → 挂载此组件 → 在 Inspector 中配置参数。
    ///
    /// 帧执行顺序：
    ///   1. Update() → Custom ECS SystemGroup.Update()（游戏逻辑）
    ///   2. Update() → EcsBridge.SyncAll()（推送到 Unity DOTS）
    ///   3. Unity 渲染管线读取 LocalTransform → Entities Graphics 渲染
    ///
    /// 子类化用法：
    ///   继承此类，重写 <see cref="OnSetup"/> 注册同步规则和游戏系统。
    /// </summary>
    public class EcsBridgeRunner : MonoBehaviour
    {
        /// <summary>EntityStore 初始容量。</summary>
        [SerializeField] private int _initialEntityCapacity = 8192;

        /// <summary>Chunk Pool 初始大小。</summary>
        [SerializeField] private int _initialChunkPoolSize = 128;

        /// <summary>桥接映射表初始容量。</summary>
        [SerializeField] private int _bridgeCapacity = 4096;

        private EcsWorld _customWorld;
        private EcsSystemGroup _systemGroup;
        private EcsBridge _bridge;
        private bool _initialized;

        /// <summary>Custom ECS 世界实例。</summary>
        public EcsWorld CustomWorld => _customWorld;

        /// <summary>Custom ECS 系统组（按添加顺序依次调度）。</summary>
        public EcsSystemGroup SystemGroup => _systemGroup;

        /// <summary>桥接管理器实例。</summary>
        public EcsBridge Bridge => _bridge;

        /// <summary>是否已成功初始化。</summary>
        public bool IsInitialized => _initialized;

        // ═══════════════════════════════════════════════════════════════
        //  生命周期
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 初始化 Custom ECS World + SystemGroup + Bridge，然后调用 <see cref="OnSetup"/>。
        /// </summary>
        protected virtual void Awake()
        {
            _customWorld = new EcsWorld(_initialEntityCapacity, _initialChunkPoolSize);
            _systemGroup = new EcsSystemGroup(_customWorld);

            World unityWorld = World.DefaultGameObjectInjectionWorld;
            if (unityWorld == null)
            {
                Debug.LogError("[EcsBridgeRunner] Unity DefaultGameObjectInjectionWorld is null. " +
                               "Ensure Unity DOTS is properly initialized.");
                return;
            }

            _bridge = new EcsBridge(_customWorld, unityWorld, _bridgeCapacity);
            _initialized = true;

            OnSetup();
        }

        /// <summary>
        /// 每帧驱动：先运行 Custom ECS 系统组，再执行桥接同步。
        /// </summary>
        protected virtual void Update()
        {
            if (!_initialized) return;

            _systemGroup.Update();
            _bridge.SyncAll();
        }

        /// <summary>
        /// 销毁时按安全顺序释放资源：Bridge → SystemGroup → CustomWorld。
        /// </summary>
        protected virtual void OnDestroy()
        {
            _bridge?.Dispose();
            _systemGroup?.Dispose();
            _customWorld?.Dispose();
            _initialized = false;
        }

        // ═══════════════════════════════════════════════════════════════
        //  子类扩展点
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 初始化回调：在 Custom World、SystemGroup、Bridge 创建完成后调用。
        /// 子类重写此方法以注册同步规则和游戏系统。
        ///
        /// 示例：
        ///   protected override void OnSetup()
        ///   {
        ///       Bridge.RegisterPositionSync&lt;GamePosition&gt;(p =&gt; new float3(p.x, p.y, p.z));
        ///       SystemGroup.Add(new MovementSystem());
        ///       SystemGroup.Add(new CombatSystem());
        ///   }
        /// </summary>
        protected virtual void OnSetup() { }
    }
}
