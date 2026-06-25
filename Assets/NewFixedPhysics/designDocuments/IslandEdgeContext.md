# IslandEdgeContext

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: DFS Split 完整上下文。封装边遍历 + contact/joint island 链表迁移所需的全部 SoA 指针。 分为两组: (A) 边遍历指针 — DFS 确定连通分量时使用; (B) [Island](Island.md) 链表指针 — 迁移 contact/joint 到新 island 时使用 (与 [IslandStore](IslandStore.md).Link/UnlinkContact/Joint 配合)。 ═══ 统一双边模型 (Contact 与 Joint 完全对称) ═══ per-contact 和 per-joint 均采用相同的双边 (dual-edge) 编码: constraintKey = constraintId * 2 + edgeIndex (edgeIndex: 0=bodyA side, 1=bodyB side)。 EdgeBodyIds[constraintId*2+0] = bodyA, EdgeBodyIds[constraintId*2+1] = bodyB。 DFS 从 body 的 per-body 链表获得 constraintKey, 解码: constraintId = key >> 1; edgeIndex = key &amp; 1; otherBody = EdgeBodyIds[constraintId * 2 + (1 - edgeIndex)]; nextKey = EdgeNextKeys[constraintId * 2 + edgeIndex]; 迁移时按 constraintId 索引 island 链表: bodyA = EdgeBodyIds[id*2+0]; bodyB = EdgeBodyIds[id*2+1]。 指针为 null 时表示对应 Store 未就绪: - 边指针全 null (HasAnyEdges==false) → SplitDirtyIslands 整体跳过; - island 链表指针 null → 跳过该类型约束的迁移 (此时 island 的 HeadContact/HeadJoint 应为 NullIndex)。
- 源码位置:
  - [Island/IslandGraph.cs:681](../Island/IslandGraph.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ContactEdgeBodyIds` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `ContactEdgeNextKeys` | int* | Contact 两端 body EntityIndex [contactId*2+edgeIndex]。 [contactId*2+0]=bodyA, [contactId*2+1]=bodyB。 DFS otherBody: ContactEdgeBodyIds[contactId*2 + (1-edgeIndex)] |
| `JointEdgeBodyIds` | int* | Contact per-body 链表下一条边 key [contactId*2+edgeIndex]。 DFS 前进: nextKey = ContactEdgeNextKeys[contactId*2 + edgeIndex] |
| `JointEdgeNextKeys` | int* | Joint 两端 body EntityIndex [jointId*2+edgeIndex]。 [jointId*2+0]=bodyA, [jointId*2+1]=bodyB。 DFS otherBody: JointEdgeBodyIds[jointId*2 + (1-edgeIndex)]。 迁移时: bodyA = [jointId*2+0], bodyB = [jointId*2+1]。 |
| `ContactIslandPrevs` | int* | Joint per-body 链表下一条边 key [jointId*2+edgeIndex]。 DFS 前进: nextKey = JointEdgeNextKeys[jointId*2 + edgeIndex] |
| `ContactIslandNexts` | int* | [ContactStore](ContactStore.md) 的 IslandPrev SoA [contactId]。 与 [IslandStore](IslandStore.md).UnlinkContact/LinkContact 配合使用。 |
| `ContactIslandIds` | int* | [ContactStore](ContactStore.md) 的 IslandNext SoA [contactId]。 |
| `JointIslandPrevs` | int* | [ContactStore](ContactStore.md) 的 IslandId SoA [contactId]。 |
| `JointIslandNexts` | int* | [JointStore](JointStore.md) 的 IslandPrev SoA [jointId]。 与 [IslandStore](IslandStore.md).UnlinkJoint/LinkJoint 配合使用。 |
| `JointIslandIds` | int* | [JointStore](JointStore.md) 的 IslandNext SoA [jointId]。 |
| `HasAnyEdges` | bool | [JointStore](JointStore.md) 的 IslandId SoA [jointId]。 |
| `HasContactIslandList` | bool | 数据成员，供类型方法读取或更新。 |
| `HasJointIslandList` | bool | 数据成员，供类型方法读取或更新。 |
| `Null` | IslandEdgeContext | 静态缓存或全局共享数据。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ContactStore](ContactStore.md), [Island](Island.md), [IslandStore](IslandStore.md), [JointStore](JointStore.md)
