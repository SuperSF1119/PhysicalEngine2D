# ContactFlag

## 开头综述

- 类型: `enum`
- 命名空间: `CustomECS.Physics`
- 说明: Contact Flags 字段位定义。[ContactFields](ContactFields.md).Flags (int, 4B) 编码全部生命周期和事件标志。 低 8 位: SimFlags (per-frame 状态, [MergeContactsJob](MergeContactsJob.md) 写入) 位 8-15: ContactFlags (持久标志, 创建时写入) 位 16: FrameAlive (本帧活跃标记, Phase 1 清零 → Phase 2 置位)
- 源码位置:
  - [Stores/ContactStore.cs:36](../Stores/ContactStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `None` | enum value | 枚举类型，用于表达固定状态或分支选项。 |
| `Touching` | enum value | 枚举类型，用于表达固定状态或分支选项。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ContactFields](ContactFields.md), [MergeContactsJob](MergeContactsJob.md)
