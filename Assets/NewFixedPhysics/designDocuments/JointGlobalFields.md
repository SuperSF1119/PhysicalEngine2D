# JointGlobalFields

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 全局关节行 SoA 字段索引。对应独立  (非各类型池内字段), 解决 7 池并行时 [Island](Island.md) 需单一扁平 jointId 的问题。 功能: [IslandSystem](IslandSystem.md) 将本块指针交给 , 与 `HeadJointKey` 编码 jointId&lt;&lt;1|edge 一致。
- 源码位置:
  - [Stores/JointStore.cs:37](../Stores/JointStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `EdgeBodies` | int | 数据成员，供类型方法读取或更新。 |
| `EdgeNextKeys` | int | 两端 Body 的 EntityIndex [jointId*2+0]=A, [jointId*2+1]=B (int×2, 8B)。 功能: DFS 连通分量遍历取对端 body。 |
| `IslandPrev` | int | per-body 关节边链表 next key [jointId*2+edge] (int×2, 8B)。 功能: 沿 BodyCold HeadJointKey 链表前进; 编码同 Contact 的 contactKey。 |
| `IslandNext` | int | [Island](Island.md) 关节链表前驱 (int, 4B)。功能: Merge/Split 链表拼接。 |
| `IslandId` | int | [Island](Island.md) 关节链表后继 (int, 4B)。功能: Merge/Split 链表拼接。 |
| `ColorIndex` | int | 所属 IslandId (int, 4B)。功能: 迁移时比对 src/dst island。 |
| `LocalGraphIndex` | int | 图着色颜色下标 (int, 4B)。功能: M03B ConstraintPrepare 写入; 求解批处理分组。 |
| `PoolJointType` | int | 着色桶内局部下标 (int, 4B)。功能: 约束图构建阶段辅助排序/去重。 |
| `PoolLocalIndex` | int | 关节类型 (int 存 , 4B)。功能: 从全局行反查 Per-Type Pool。 |
| `MassRevisionSnapA` | int | 对应类型池内 SoA 下标 (int, 4B)。功能: 与 `PoolLocalIndex` 对齐。 |
| `MassRevisionSnapB` | int | Prepare 阶段记录的 Body A 质量版本快照 (int 承载 ushort 值; -1 = 尚未与本帧对齐)。 功能: 与 [PhysicsWorld](PhysicsWorld.md).BodyMassRevisions 比对, 触发关节冲量/有效质量缓存失效。 |
| `SetIndex` | int | Body B 侧质量版本快照, 语义同 。 |
| `FieldCount` | int | SetIndex (byte, 1B per slot)。M06 贡献: Sleep/Wake 时标记 AwakeSet(2) / SleepingSet(3)。 PrepareColoring 仅对 SetIndex == AwakeSet(2) 的 joint 着色 (跳过 sleeping)。 创建时初始化为 AwakeSetIndex(2)。休眠时设为 SleepingSetIndex(3)。唤醒时恢复 AwakeSetIndex(2)。 功能: M06 休眠/唤醒 — joint 状态标记 (不迁移数据, 只翻标记)。 |
| `ElemSizes` | int[] | 本块用户字段个数 (不含 SideStore 系统列)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[Island](Island.md), [IslandSystem](IslandSystem.md), [PhysicsWorld](PhysicsWorld.md)
