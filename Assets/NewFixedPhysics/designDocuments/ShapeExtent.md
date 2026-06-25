# ShapeExtent

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 形状范围。记录形状的最小/最大包围距离。 功能: CCD (#10) 使用 MinExtent 和 MaxExtent 计算安全步长。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:355](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `MinExtent` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `MaxExtent` | [FP](FP.md) | 最小包围距离 (质心到最近表面) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md)
