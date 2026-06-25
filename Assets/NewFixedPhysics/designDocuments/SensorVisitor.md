# SensorVisitor

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Sensor 重叠列表中的一个条目。标识一个与 Sensor 重叠的 Shape。 包含 Generation 用于检测 Shape 被销毁后重建的情况。 大小: 8B (可 4-wide SIMD 比较)。排序键 = ShapeIndex。 对标 Box2D v3 b2Visitor。
- 源码位置:
  - [Stores/SensorStore.cs:33](../Stores/SensorStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ShapeIndex` | int | 数据成员，供类型方法读取或更新。 |
| `Generation` | ushort | 重叠 Shape 的 PackedShapeId (EntityIndex(24)\|SlotIndex(8)) |
| `Pad` | ushort | 重叠 Shape 的代际版本号 (悬空引用检测: 销毁后重建同 slot → generation 递增) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [CompareTo](#compareto) | `other)` | SensorVisitor | 调用方传入的业务参数。 |

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。

## CompareTo

对齐填充 (凑满 8B)

- 签名:

```csharp
public int CompareTo(SensorVisitor other) => ShapeIndex.CompareTo(other.ShapeIndex);
```

- 源码位置: [Stores/SensorStore.cs:43](../Stores/SensorStore.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `other)` | SensorVisitor | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
