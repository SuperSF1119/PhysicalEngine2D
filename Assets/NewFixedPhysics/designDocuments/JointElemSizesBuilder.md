# JointElemSizesBuilder

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 内部工具: 生成「公共 6 列 + N 列 long」的 ElemSizes 数组。 功能: 减少七种类型重复样板, 保证前缀字节布局一致。
- 源码位置:
  - [Stores/JointStore.cs:163](../Stores/JointStore.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [CommonPlusLongs](#commonpluslongs) | `extraLongColumns` | int | 调用方传入的业务参数。 |

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。

## CommonPlusLongs

- 签名:

```csharp
internal static int[] CommonPlusLongs(int extraLongColumns)
```

- 源码位置: [Stores/JointStore.cs:164](../Stores/JointStore.cs)
- 返回值: `int[]`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `extraLongColumns` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int n`.
2. 更新 `var sizes`.
3. 更新 `sizes[JointPoolCommonFields.BodyHandleA]`.
4. 更新 `sizes[JointPoolCommonFields.BodyHandleB]`.
5. 更新 `sizes[JointPoolCommonFields.BodyEntityIdxA]`.
6. 更新 `sizes[JointPoolCommonFields.BodyEntityIdxB]`.
7. 更新 `sizes[JointPoolCommonFields.Flags]`.
8. 更新 `sizes[JointPoolCommonFields.IslandGraphSlot]`.
9. 循环处理 `for (int i = JointPoolCommonFields.FieldCount; i < n; i++)`.
10. 更新 `sizes[i]`.
11. 返回 `sizes`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointPoolCommonFields](JointPoolCommonFields.md)
