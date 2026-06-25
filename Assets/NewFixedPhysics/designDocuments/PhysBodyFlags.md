# PhysBodyFlags

## 开头综述

- 类型: `enum`
- 命名空间: `CustomECS.Physics`
- 说明: Body InChunk 标志位, 存储在 .Flags。 仅包含创建时设定的不变标志 (SIMD Chunk 迭代可见)。 每帧可变标志 (IsSpeedCapped/IsFast) 存储在 [BodySimSoA](BodySimSoA.md) (瞬态 SoA), 避免 TGS 子步内写回 Chunk 造成 cache line 脏化。 对标 Box2D v3 per-body 标志。
- 源码位置:
  - [Components/PhysicsEnums.cs:81](../Components/PhysicsEnums.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `None` | enum value | 枚举类型，用于表达固定状态或分支选项。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodySimSoA](BodySimSoA.md)
