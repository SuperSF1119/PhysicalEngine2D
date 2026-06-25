# Island

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 物理岛屿数据结构。64B = 1 cache line, 存储在 [IslandStore](IslandStore.md).Block 中。 维护 Body/Contact/Joint 三条双向链表 + union-find + 分裂跟踪 + 状态标记。 M03A 管理拓扑, M03B 消费 AwakeIslands 做 Gather/Solve, M06 消费做 Sleep/Wake。
- 源码位置:
  - [Stores/IslandStore.cs:63](../Stores/IslandStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `HeadBody` | int | 数据成员，供类型方法读取或更新。 |
| `TailBody` | int | Body 链表头 EntityIndex (-1 = 空链表)。 功能: island body 遍历起点 — DFS Split / Gather / Sleep 判定入口 |
| `BodyCount` | int | Body 链表尾 EntityIndex (-1 = 空链表)。 功能: 链表尾插优化 — LinkBody O(1) 尾插 |
| `HeadContact` | int | 岛内 Body 数量。 功能: 快速统计 — DirtyIslandIds 排序优先级 / [IslandSolveData](IslandSolveData.md).SimBodyCount 基础 |
| `TailContact` | int | Contact 链表头 ContactId (-1 = 空链表)。 功能: island contact 遍历 — ConstraintPrepare 构建约束 / DFS Split 边遍历 |
| `ContactCount` | int | Contact 链表尾 ContactId。 功能: 链表尾插优化 — LinkContact O(1) 尾插 |
| `HeadJoint` | int | 岛内 Contact 数量。 功能: 快速统计 — [IslandSolveData](IslandSolveData.md).ContactCount / 着色分配 |
| `TailJoint` | int | Joint 链表头 jointId (-1 = 空链表)。island 链表按 jointId 索引 (非 jointKey)。 功能: island joint 遍历 — ConstraintPrepare 构建约束 |
| `JointCount` | int | Joint 链表尾 jointId。 功能: 链表尾插优化 — LinkJoint O(1) 尾插 |
| `ParentIsland` | int | 岛内 Joint 数量 (所有类型合计)。 功能: 快速统计 — [IslandSolveData](IslandSolveData.md).JointCount |
| `ConstraintRemoveCount` | int | Union-Find 父节点 IslandId (-1 = 自身为根)。 功能: 两阶段 Merge Phase A — Contact/Joint 创建时只做 union-find 标记 |
| `SetIndex` | int | 约束移除计数 (>0 表示该 island 可能需要分裂)。 功能: dirty 标记源 — MarkDirty 递增, Split 后清零 |
| `LocalIndex` | int | 集合索引: AwakeSetIndex(2) 或 SleepingSetIndex(3)。 功能: M06 Flag-based 休眠 — 逻辑标记, 非物理数据迁移 |
| `_pad0` | int | 在 AwakeIslands 列表中的下标 (仅 SetIndex==Awake 时有效, -1 = sleeping)。 功能: AwakeIslands swap-remove 维护 — 保持 O(1) 移除 |
| `_pad1` | int | 保留填充 (使 Island 总大小 = 64B = 1 cache line)。 当前布局: 13 × int (52B) + 3 × int padding (12B) = 64B。 |
| `_pad2` | int | 实例状态字段，由类内部方法读写。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [CreateEmpty](#createempty) | 无 | 无 | 无 |

### 内部引用

[IslandSolveData](IslandSolveData.md), [IslandStore](IslandStore.md)

## CreateEmpty

- 签名:

```csharp
public static Island CreateEmpty()
```

- 源码位置: [Stores/IslandStore.cs:134](../Stores/IslandStore.cs)
- 返回值: `[Island](Island.md)`

### 入参

无

### 伪代码

1. 返回 `new Island`.
2. 更新 `HeadBody`.
3. 更新 `TailBody`.
4. 更新 `BodyCount`.
5. 更新 `HeadContact`.
6. 更新 `TailContact`.
7. 更新 `ContactCount`.
8. 更新 `HeadJoint`.
9. 更新 `TailJoint`.
10. 更新 `JointCount`.
11. 更新 `ParentIsland`.
12. 更新 `ConstraintRemoveCount`.
13. 更新 `SetIndex`.
14. 更新 `LocalIndex`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[IslandConstants](IslandConstants.md)
