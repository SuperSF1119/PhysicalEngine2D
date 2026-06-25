# JointPoolCommonFields

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 七种关节 SideStoreBlock 共享的公共 SoA 列下标 (列顺序与各 *JointFields.ElemSizes 前缀一致)。 功能: CreateJoint / Prepare 阶段统一读写元数据。
- 源码位置:
  - [Stores/JointStore.cs:132](../Stores/JointStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyHandleA` | int | 数据成员，供类型方法读取或更新。 |
| `BodyHandleB` | int | Body A 句柄原始位型 (long, 8B)。功能: 公共 API 与缓存刷新。 |
| `BodyEntityIdxA` | int | Body B 句柄原始位型 (long, 8B)。功能: 公共 API 与缓存刷新。 |
| `BodyEntityIdxB` | int | Body A EntityIndex (int, 4B)。功能: 快速索引 EntityStore / MassRevision。 |
| `Flags` | int | Body B EntityIndex (int, 4B)。功能: 同上。 |
| `IslandGraphSlot` | int | 标志位 (int, 4B): CollideConnected / Enabled 等。功能: 过滤与生命周期。 |
| `FieldCount` | int | 指向  行的扁平 jointId (int, 4B)。 功能: 从类型池行定位全局岛图行; 与 [IslandGraph](IslandGraph.md) 中 jointId 一致。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[IslandGraph](IslandGraph.md)
