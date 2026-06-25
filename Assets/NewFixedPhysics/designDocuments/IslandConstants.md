# IslandConstants

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 岛屿系统常量。
- 源码位置:
  - [Stores/IslandStore.cs:33](../Stores/IslandStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `NullIndex` | int | 数据成员，供类型方法读取或更新。 |
| `AwakeSetIndex` | int | 空索引 (表示链表终止或无归属)。 |
| `SleepingSetIndex` | int | Awake 集合索引 (逻辑标记, 非物理位移)。 功能: [Island](Island.md).SetIndex 标记 — 表示 island 处于清醒状态, 参与求解。 |
| `MaxSplitsPerStep` | int | Sleeping 集合索引 (逻辑标记)。 功能: [Island](Island.md).SetIndex 标记 — 表示 island 已休眠, 跳过求解。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[Island](Island.md)
