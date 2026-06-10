# FixedQueryFilter

> 所属模块: [M01 CollisionFilter](../Module_01_CollisionFilter.md)  
> 目标文件: `Collision/CollisionFilter.cs`  
> 对齐: Box2D `b2QueryFilter`

## 职责

世界查询 (RayCast / OverlapAABB / ShapeCast) 专用的精简过滤器。不含 GroupIndex，因为查询不涉及形状成组逻辑。

## 所属关系

- **派生自**: `FixedFilter` 的子集 — 通过 `FromFilter()` 丢弃 GroupIndex 构造
- **独立使用**: 不属于任何存储结构的成员, 作为 WorldQuery API 的参数传入
- **使用者**: `CollisionFilterFunc.ShouldQueryHit` 读取字段进行查询过滤

## 结构体定义

```csharp
[StructLayout(LayoutKind.Sequential)]
public struct FixedQueryFilter  // 8 bytes (4+4)
```

## 字段

| 字段 | 类型 | 大小 | 默认值 | 说明 |
|------|------|------|--------|------|
| `CategoryBits` | `uint` | 4B | `0x0001u` | 查询者自身的碰撞类别位 (32 层) |
| `MaskBits` | `uint` | 4B | `uint.MaxValue` | 查询可以命中哪些类别的掩码位 (32 层) |

## 静态方法

### `Default()`

```csharp
/// <summary>
/// 默认查询过滤器: category=0x0001, mask=all。可命中所有 Shape。
/// </summary>
public static FixedQueryFilter Default()
```

### `Create(uint category, uint mask)`

```csharp
/// <summary>
/// 创建指定 category/mask 的查询过滤器。
/// 示例: 只查询敌人层 → Create(0x01, ENEMY_LAYER)
/// </summary>
public static FixedQueryFilter Create(uint category, uint mask)
```

### `FromFilter(in FixedFilter filter)`

```csharp
/// <summary>
/// 从完整 FixedFilter 构造查询过滤器 (丢弃 GroupIndex)。
/// 用途: 以某个 Shape 的碰撞层配置发起查询。
/// </summary>
public static FixedQueryFilter FromFilter(in FixedFilter filter)
```

## 使用场景

| 场景 | 代码 |
|------|------|
| 射线检测所有物体 | `FixedQueryFilter.Default()` |
| 射线只检测敌人 | `FixedQueryFilter.Create(0x01, ENEMY_BIT)` |
| 以玩家碰撞层查询 | `FixedQueryFilter.FromFilter(playerShape.Filter)` |

## 与 CollisionFilterFunc 的关系

`CollisionFilterFunc.ShouldQueryHit()` 接收 QueryFilter 的字段和目标 Shape 的 category/mask 进行匹配。
