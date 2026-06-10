# Module 05: 关节约束 (Joint Constraints)

> 依赖模块: M03 (TGS 求解管线 + 图着色 + BodyStateSoA)  
> 被依赖: M06 (Sleep/Islands — 关节连接 body 到 island)  
> 复用源码: `DistanceJointFunc.cs` (~271行), `RevoluteJointFunc.cs` (~258行), `PrismaticJointFunc.cs` (~327行), `WeldJointFunc.cs` (~201行), `OtherJointFunc.cs` (~642行, Wheel+Motor+Mouse), `JointTypes.cs` (~421行, Per-Type SoA 容器定义)  
> 贡献 Infrastructure: [JointStore](Infrastructure/JointStore.md) 全部字段, [PhysicsWorld](Infrastructure/PhysicsWorld.md) JointStore 引用

---

## 1. 模块职责

7 种关节的数据定义、创建/销毁、求解集成:

| 关节类型 | 用途 | 自由度 | 特殊 |
|---------|------|--------|------|
| **Distance** | 两点距离约束 (弹簧/刚杆) | 1 (距离) | 支持 min/max range + spring |
| **Revolute** | 铰链 (旋转关节) | 1 (角度) | 角度限制 + 马达 |
| **Prismatic** | 滑轨 (平移关节) | 1 (平移) | 平移限制 + 马达 |
| **Weld** | 焊接 (刚性连接) | 0 | 可配置柔性 (频率/阻尼) |
| **Wheel** | 车轮 (弹簧 + 马达) | 2 (平移+旋转) | 悬挂弹簧 + 驱动马达 |
| **Motor** | 位置/旋转马达 | 2 (平移+旋转) | 目标偏移 + 最大力/扭矩 |
| **Mouse** | 鼠标拖拽 (仅 body B) | 2 (平移) | 单 body, 无 useBias |

---

## 2. 性能设计原则

- **Per-Type Pool 全 SoA**: 7 种关节类型独立池, 每池内全 SoA 布局, 取代 JointUnion (零内存浪费)
- **统一 SIMD WarmStart**: 7 种关节的 WarmStart 统一为 `JointConstraintFPW4` 内核 (Prepare 预计算, 混合类型打包)
- **Per-Color 标量 Solve**: 当前 M05 正式口径为每色内标量 `JointWorkItem` 求解, 通过图着色保证同色 body 不冲突
- **Stage B Per-Type SIMD Solve**: per-type FPW4 4-wide 求解作为后续优化单独设计, 详见 [JointSolveSIMD_StageB.md](M05/JointSolveSIMD_StageB.md)
- **统一图着色**: 与 Contact 共享 **Per-Island IslandConstraintGraph** (同一 island-local BodySet), 当前记录 per-color joint work items; per-type 分组仅用于 Stage B
- **Body 数据本地化**: InvMass/InvI/LocalCenter 缓存到 Joint SoA, Revision 脏检查刷新, Solve 零 ECS 随机读
- **Softness 复用**: 关节使用 M03 的 Softness 机制 (JointHertz/JointDamping)
- **GlobalJointBlock 桥接**: body/island 链表使用扁平 `jointId/jointKey = jointId*2+edge`; per-type 求解通过 `PoolJointType + PoolLocalIndex` 路由
- **PackedJointRef**: 仅用于 AwakeJointRefs 的类型分发 (JointType + PoolLocalIndex), 不用于 body/island 链表

---

## 3. 类设计文档

- [JointTypes](M05/JointTypes.md) — JointType 枚举 + 7 种关节 Per-Type SoA 容器 + JointDef (已废弃: JointSim/JointUnion)
- [DistanceJoint](M05/DistanceJoint.md) — 距离约束求解
- [RevoluteJoint](M05/RevoluteJoint.md) — 铰链约束求解
- [PrismaticJoint](M05/PrismaticJoint.md) — 滑轨约束求解
- [WeldJoint](M05/WeldJoint.md) — 焊接约束求解
- [WheelMotorMouseJoint](M05/WheelMotorMouseJoint.md) — Wheel/Motor/Mouse 约束求解 (共文件)
- [JointSolverIntegration](M05/JointSolverIntegration.md) — 关节与 TGS 管线、图着色的集成
- [JointLifecycle](M05/JointLifecycle.md) — 关节创建/销毁/body 边链表

---

## 4. 类之间的关系

### 4.1 所属关系 (GlobalJointBlock + Per-Type Pool 架构)

```
PhysicsWorld
    ├── has-a JointStore
    │     ├── GlobalJointBlock                         — 扁平 jointId 拓扑桥接层
    │     │     ├── EdgeBodies[jointId*2+edge]          — body→joint/DFS 对端 body
    │     │     ├── EdgeNextKeys[jointId*2+edge]        — BodyCold.HeadJointKey 链表 next
    │     │     ├── IslandPrev/IslandNext/IslandId      — M03A/M06 island joint 链表
    │     │     └── PoolJointType + PoolLocalIndex      — 路由到 per-type SoA
    │     ├── DistancePool (SideStoreBlock)             — 距离关节全 SoA
    │     ├── RevolutePool (SideStoreBlock)             — 铰链关节全 SoA
    │     ├── PrismaticPool, WeldPool, WheelPool, MotorPool, MousePool
    │     ├── AwakeJointRefs[] (PackedJointRef 密集列表)     — 全类型统一
    │     ├── AwakeJointGlobalIds[]                          — awake 项对应 jointId
    │     ├── JointToAwakePos[jointId]                        — O(1) swap-back 映射
    │     └── BodyMassRevisions* (Body 缓存脏检查)
    │
    │   每个 per-type SideStoreBlock 包含:
    │     ├── Per-Type 关节数据: 配置+缓存Body+Prepare+冲量 4层
    │     ├── BodyHandleA/B*, BodyEntityIdxA/B* (元数据 SoA)
    │     ├── IslandGraphSlot[j] = jointId
    │     ├── Flags / ColorIndex / LocalIndex 等求解元数据
    │     └── Free list + Revision
    │
    └── has-a IslandStore
          └── IslandSolveData (per awake island)
                └── IslandConstraintGraph (per-island, 取代全局 ConstraintGraph)
                      └── GraphColor[0..11]
                            ├── ContactConstraints     — M03 contact (SIMD FPW4)
                            ├── JointWorkItems         — M05 Stage A scalar solve items
                            └── GraphColorJoints       — Stage B per-type SIMD 分组索引 (Deferred)
                                  ├── TypeStartOffsets[8]
                                  └── PoolIndices[]    — 按类型分段

Body (ECS Archetype)
    └── BodyColdData
          └── HeadJointKey (int jointKey) + JointCount — body 的关节链表头

Joint 拓扑 (GlobalJointBlock)
    ├── jointId                             — 全局扁平拓扑行
    ├── jointKey = jointId*2+edge           — body 边链表 key
    ├── IslandId / IslandPrev / IslandNext  — 所属岛屿 (M03A/M06)
    └── PoolJointType + PoolLocalIndex      — 路由到 per-type 求解数据
```

### 4.2 关节求解在 TGS 中的位置

```
TGS 子步循环 (每子步):
    ┌─ IntegrateVelocities
    │
    ├─ [sub==0] WarmStart
    │    ├── Contact WarmStart (SIMD, per-color)
    │    └── Joint WarmStart (SIMD FPW4 统一内核, per-color) ← NEW
    │
    ├─ Solve with bias
    │    ├── Contact Solve (SIMD, per-color)
    │    └── Joint Solve (scalar, per-color, useBias=true)  ← NEW
    │
    ├─ IntegratePositions
    │
    └─ Solve without bias
         ├── Contact Solve (SIMD, per-color)
         └── Joint Solve (scalar, per-color, useBias=false) ← NEW

子步后 (一次):
    ├── Contact ApplyRestitution
    └── Contact StoreImpulses
    (Joint 不需要单独 Store 阶段 — Solve 直接写 Per-Type SoA Impulse, 详见 JointSolverIntegration §6)
```

**关键**: 关节与 Contact 在每色内交替求解, 不是先全部 Contact 再全部 Joint。每色先 Contact 后 Joint (或反之, 可调)。

---

## 5. 使用说明

### 5.1 创建关节

```csharp
var def = DistanceJointDef.Default();
def.BodyIdA = bodyA;
def.BodyIdB = bodyB;
def.LocalAnchorA = new FVector2(FP.Zero, FP.One);
def.LocalAnchorB = new FVector2(FP.Zero, -FP.One);
def.Length = FP.FromFloat(2.0f);
def.EnableSpring = true;
def.Hertz = FP.FromFloat(30.0f);
def.DampingRatio = FP.One;

JointHandle joint = PhysicsWorld.CreateDistanceJoint(ref world, def);
```

### 5.2 销毁关节

```csharp
PhysicsWorld.DestroyJoint(ref world, joint);
// 自动: 从 body 边链表移除, 从 island 移除, 从 graph color 移除
```

### 5.3 运行时修改

```csharp
// 修改 revolute joint 马达速度 (Per-Type Pool 直接访问)
var (type, poolLocalIndex) = world.JointStore.Resolve(jointHandle);
ref var pool = ref world.JointStore.RevolutePool;
pool.GetMotorSpeed(poolLocalIndex) = FP.FromFloat(5.0f);
pool.GetMaxMotorTorque(poolLocalIndex) = FP.FromFloat(100.0f);
pool.GetEnableMotor(poolLocalIndex) = true;
```

---

## 6. 注意事项

### 6.1 ~~JointUnion 内存浪费~~ (已废弃)

> **架构变更**: JointUnion + JointSim 已被 **GlobalJointBlock + Per-Type SoA** 替代。`GlobalJointBlock` 负责扁平拓扑, 7 种关节各自独立 `SideStoreBlock` 负责求解数据, 零内存浪费。  
> 详见 [JointTypes.md §架构变更](M05/JointTypes.md)。

### 6.2 标量求解的并行度

关节数量少, 每色可能只有 1-10 个关节。IJobParallelFor 的调度开销可能超过收益。对于关节数 < 32 的颜色, 考虑直接在主线程循环执行。

### 6.3 Mouse Joint 的特殊性

Mouse Joint 只有一个 body (B), body A 被视为世界固定锚点。Solve 无 useBias 参数 (硬约束)。在图着色中, Mouse Joint 仅占用 bodyB 的 BitSet 位。

### 6.4 CollideConnected

`JointDef.CollideConnected` 默认 false: 普通双 body 关节连接的两个 body 默认不产生碰撞。M05 通过 `BodyCold.NoCollideBodyIds` 的对称 int4 槽位维护该语义, M01/M02 NarrowPhase 只消费该 fast path。

正式策略为 **不静默降级**:

- `CollideConnected=true`: 不写 `NoCollideBodyIds`, 连接体允许碰撞。
- `CollideConnected=false`: 创建前必须预检双方 `NoCollideBodyIds` 是否已包含对端或仍有空槽。
- 若可写入, 创建成功后登记 pair refcount, 并把双方实体索引写入对称槽位。
- 若任一端四槽已满且 pair 不存在, 创建必须失败并返回 `JointHandle.Null` / `NoCollideCapacityExceeded`; 不得创建后把 flag 静默改成 `CollideConnected=true`。
- 失败路径必须保持无副作用: 不分配 per-type slot, 不写 GlobalJointBlock, 不链接 body 边链表, 不合并 island。
- Mouse Joint 为单 body 关节, 固定跳过 `CollideConnected` / `NoCollideBodyIds` 维护。

若后续需要支持超过 4 个 no-collide peer, 应单独设计 pair-table fallback, 并同步扩展 NarrowPhase 查询。Stage A 不提供该 fallback。

### 6.5 关节断裂 (未实现)

Box2D v3 不内置关节断裂。如需此功能, 用户在事件回调中检查关节力/扭矩, 超阈值时销毁关节。

---

## 7. 管线集成点

```
#05 ConstraintPrepareSystem (统一 5 阶段):
    Phase 0: GatherBodyStates — 遍历 awake body chunks, 建立 EntityToSim, 填充 BodyStateSoA
    Phase 1: graph.PrepareColoring(bodyCapacity) — 重置 BitSet
    Phase 2-3: Contact Coloring + Build SIMD/Overflow Constraints
    Phase 4: Joint Coloring — 遍历 AwakeJointRefs (密集列表, 详见 JointLifecycle §4b),
             对每个 awake joint 调用 AssignJointColor()
    Phase 5: Joint Prepare — 对每个 awake joint, type-switch 分发 XxxJointFunc.Prepare()
             从 BodySimSoA 读 Transform, 从 Joint SoA 缓存/BodyMassRevisions 读质量与 LocalCenter
             写 Per-Type SideStoreBlock: 世界锚点 + 有效质量 + Softness + BodySoAIndex

#06-#09 TGS 子步循环 (Solver 子步 + Restitution + StoreImpulses + FinalizePositions):
    WarmStartJoints (sub==0, per-color, SIMD FPW4 统一内核)
    SolveJoints (per-color, scalar, useBias=true/false)
    
(Joint 无 StoreImpulses: Solve 已直接写入 Per-Type SoA Impulse, 不需要额外 Store 阶段)
    
#03 IslandSystem (M06):
    关节连接作为岛屿 merge 的依据
    Wake/Sleep 时同步维护 AwakeJointRefs 密集列表
```

---

## 8. 性能分析 (Per-Type SoA + WarmStart SIMD)

| 指标 | 旧 (JointUnion 标量) | M05 Stage A |
|------|---------------------|-------------|
| PrepareJoint | ~100-300 cycles/joint | ~80-250 cycles (缓存命中跳过 ECS 读) |
| WarmStartJoint | ~30-50 cycles/joint | ~10-15 cycles (JointConstraintFPW4 4-wide) |
| SolveJoint (per sub-step) | ~100-200 cycles/joint | 标量 per-color, 不承诺 FPW4 batch |
| 图着色 | O(J × K) | O(J × K) + per-color JointWorkItems |
| 总计 (100 joints, 4 sub-steps) | ~0.5ms @3GHz | 以 Stage A 实测为准 |
| 内存 | ~500B/joint × 100 = **~49.5 KB** | ~340B/joint × 100 = **~37.3 KB** (−25%) |

> Stage B 目标: 将 `SolveJoint` 从 per-color scalar 升级为 per-type FPW4 4-wide batch。该优化不属于 M05 Stage A 验收范围, 设计草案见 [JointSolveSIMD_StageB.md](M05/JointSolveSIMD_StageB.md)。

---

## 9. 目标文件清单

### M05 自有文件

| 文件 | 内容 |
|------|------|
| `Joints/DistanceJointFunc.cs` | Distance 约束 Prepare/WarmStart/Solve |
| `Joints/RevoluteJointFunc.cs` | Revolute 约束 |
| `Joints/PrismaticJointFunc.cs` | Prismatic 约束 |
| `Joints/WeldJointFunc.cs` | Weld 约束 |
| `Joints/OtherJointFunc.cs` | Wheel/Motor/Mouse 约束 |
| `Joints/JointTypes.cs` | 7 种关节 struct + Def + Per-Type SoA 容器 |
| `Joints/JointSolverDispatch.cs` | type switch 分发 (Prepare/WarmStart/Solve) |
| `Systems/JointPrepareSystem.cs` | 关节准备 + 图着色分配 |
| `M05/JointSolveSIMD_StageB.md` | Stage B: per-type FPW4 Solve 后续设计方案 |

### M05 向 Infrastructure 贡献的字段

| Infrastructure 文件 | M05 贡献 |
|---------------------|---------|
| `Stores/JointStore.cs` | GlobalJointBlock + 7 × per-type SideStoreBlock, AwakeJointRefs/AwakeJointGlobalIds, BodyMassRevisions, PackedJointRef 路由 |
| `Core/PhysicsWorld.cs` | JointStore 引用, JointHertz, JointDampingRatio 默认值 |
| `Core/PhysicsSettings.cs` | JointHertz, JointDampingRatio |
| `Core/HandleTypes.cs` | JointHandle (TypeTag 3-bit + PoolLocalIndex 21-bit) |
| `Stores/ContactStore.cs` | CollideConnected 标志 (与 M01 协作) |
