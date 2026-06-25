# IslandFields

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: [Island](Island.md) SoA 字段索引常量。通过 [IslandStore](IslandStore.md).Block.GetArray&lt;T&gt;(fieldIndex) 访问。 单字段: [Island](Island.md) 结构体 (64B, 整块存储, 内部字段通过 struct 偏移访问)。
- 源码位置:
  - [Stores/IslandStore.cs:234](../Stores/IslandStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `IslandData` | int | 数据成员，供类型方法读取或更新。 |
| `FieldCount` | int | [Island](Island.md) 数据 (64B 结构体, 包含 head body/contact/joint + 计数 + flags)。 功能: SideStoreBlock 的唯一用户字段, 整个 [Island](Island.md) struct 作为一个 SoA 元素。 |
| `ElemSizes` | int[] | 字段数。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[Island](Island.md), [IslandStore](IslandStore.md)
