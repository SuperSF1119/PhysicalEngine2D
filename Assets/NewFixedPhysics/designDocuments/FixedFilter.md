# FixedFilter

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 碰撞过滤器。32 个碰撞层 (uint) + 16-bit 碰撞组索引。 逻辑 10 bytes (4+4+2), 物理 12 bytes (CLR 对齐到 4B 边界)。 相比 Box2D 原版 (ulong category/mask + int group = 20B), 节省 10B/shape, 且 32 个碰撞层对 2D 游戏完全足够。 过滤规则 (优先级从高到低): 1. GroupIndex 优先: 同组正值=强制碰撞, 同组负值=强制不碰撞 2. 不同组或组为 0: 回退到 CategoryBits/MaskBits 双向位掩码检查 存储位置: Companion Chunk [ShapeBP](ShapeBP.md) 组件 (SoA 拆分: CategoryBits + MaskBits + GroupIndex)
- 源码位置:
  - [Collision/CollisionFilter.cs:42](../Collision/CollisionFilter.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `CategoryBits` | uint | 数据成员，供类型方法读取或更新。 |
| `MaskBits` | uint | 分类位掩码 (32 bit)。标识此 Shape 所属的碰撞类别。 功能: BroadPhase/NarrowPhase 碰撞过滤 — 与对方 MaskBits 进行 AND 测试 |
| `GroupIndex` | short | 掩码位掩码 (32 bit)。标识此 Shape 可与哪些类别发生碰撞。 功能: BroadPhase/NarrowPhase 碰撞过滤 — 与对方 CategoryBits 进行 AND 测试 |
| `Default` | FixedFilter | 碰撞组索引 (16 bit)。优先级高于 category/mask。 0 = 使用 category/mask 规则。 正值 = 相同正组号的形状始终碰撞 (忽略 category/mask)。 负值 = 相同负组号的形状永不碰撞 (忽略 category/mask)。 不同组号 = 回退到 category/mask 规则。 功能: NarrowPhase 碰撞过滤 — GroupIndex 优先于 Bits 判断 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `category` | uint | 调用方传入的业务参数。 |
| [Create](#create) | `mask` | uint | 调用方传入的业务参数。 |
| [Create](#create) | `category` | uint | 调用方传入的业务参数。 |
| [Create](#create) | `mask` | uint | 调用方传入的业务参数。 |
| [Create](#create) | `groupIndex` | short | 句柄或标识，用于定位存储记录。 |

### 内部引用

[ShapeBP](ShapeBP.md)

## Create

- 签名:

```csharp
public static FixedFilter Create(uint category, uint mask)
```

- 源码位置: [Collision/CollisionFilter.cs:76](../Collision/CollisionFilter.cs)
- 返回值: `[FixedFilter](FixedFilter.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `category` | uint | 调用方传入的业务参数。 |
| `mask` | uint | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new FixedFilter`.
2. 更新 `CategoryBits`.
3. 更新 `MaskBits`.
4. 更新 `GroupIndex`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Create

- 签名:

```csharp
public static FixedFilter Create(uint category, uint mask, short groupIndex)
```

- 源码位置: [Collision/CollisionFilter.cs:95](../Collision/CollisionFilter.cs)
- 返回值: `[FixedFilter](FixedFilter.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `category` | uint | 调用方传入的业务参数。 |
| `mask` | uint | 调用方传入的业务参数。 |
| `groupIndex` | short | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `new FixedFilter`.
2. 更新 `CategoryBits`.
3. 更新 `MaskBits`.
4. 更新 `GroupIndex`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。
