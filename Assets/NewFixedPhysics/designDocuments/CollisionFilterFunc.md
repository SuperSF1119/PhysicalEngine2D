# CollisionFilterFunc

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 碰撞过滤判定函数集合。提供 4 个无状态静态函数, 覆盖物理管线中所有需要过滤判定的位置。 设计原则: 零分配、零虚调用、Burst 可编译。BroadPhase 热路径保持无分支以支持 SIMD 向量化。 方法概览: - ShouldCollideFast: BroadPhase Phase B 热路径, 仅 category/mask, 无分支 (~5 cycles/pair) - ShouldCollideFull: NarrowPhase 入口, category/mask + GroupIndex, 1 branch - ShouldQueryHit: WorldQuery 过滤, QueryFilter vs Shape, 无分支 - ShouldCollideConnected: NarrowPhase 入口, Joint 连接体检查 (M05 依赖)
- 源码位置:
  - [Collision/CollisionFilter.cs:206](../Collision/CollisionFilter.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [ShouldCollideFast](#shouldcollidefast) | `categoryA` | uint | 调用方传入的业务参数。 |
| [ShouldCollideFast](#shouldcollidefast) | `maskA` | uint | 调用方传入的业务参数。 |
| [ShouldCollideFast](#shouldcollidefast) | `categoryB` | uint | 调用方传入的业务参数。 |
| [ShouldCollideFast](#shouldcollidefast) | `maskB` | uint | 调用方传入的业务参数。 |
| [ShouldCollideFull](#shouldcollidefull) | `categoryA` | uint | 调用方传入的业务参数。 |
| [ShouldCollideFull](#shouldcollidefull) | `maskA` | uint | 调用方传入的业务参数。 |
| [ShouldCollideFull](#shouldcollidefull) | `groupA` | short | 调用方传入的业务参数。 |
| [ShouldCollideFull](#shouldcollidefull) | `categoryB` | uint | 调用方传入的业务参数。 |
| [ShouldCollideFull](#shouldcollidefull) | `maskB` | uint | 调用方传入的业务参数。 |
| [ShouldCollideFull](#shouldcollidefull) | `groupB` | short | 调用方传入的业务参数。 |
| [ShouldQueryHit](#shouldqueryhit) | `queryCat` | uint | 调用方传入的业务参数。 |
| [ShouldQueryHit](#shouldqueryhit) | `queryMask` | uint | 调用方传入的业务参数。 |
| [ShouldQueryHit](#shouldqueryhit) | `shapeCat` | uint | 调用方传入的业务参数。 |
| [ShouldQueryHit](#shouldqueryhit) | `shapeMask` | uint | 调用方传入的业务参数。 |
| [ShouldCollideConnected](#shouldcollideconnected) | `bodyIndexA` | int | 句柄或标识，用于定位存储记录。 |
| [ShouldCollideConnected](#shouldcollideconnected) | `bodyIndexB` | int | 句柄或标识，用于定位存储记录。 |
| [ShouldCollideConnected](#shouldcollideconnected) | `headJointKeyA` | int | 调用方传入的业务参数。 |
| [ShouldCollideConnected](#shouldcollideconnected) | `jointStore` | [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 内部引用

[JointStore](JointStore.md)

## ShouldCollideFast

- 签名:

```csharp
public static bool ShouldCollideFast( uint categoryA, uint maskA, uint categoryB, uint maskB)
```

- 源码位置: [Collision/CollisionFilter.cs:208](../Collision/CollisionFilter.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `categoryA` | uint | 调用方传入的业务参数。 |
| `maskA` | uint | 调用方传入的业务参数。 |
| `categoryB` | uint | 调用方传入的业务参数。 |
| `maskB` | uint | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `(categoryA & maskB) != 0 & (categoryB & maskA) != 0`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ShouldCollideFull

- 签名:

```csharp
public static bool ShouldCollideFull( uint categoryA, uint maskA, short groupA, uint categoryB, uint maskB, short groupB)
```

- 源码位置: [Collision/CollisionFilter.cs:229](../Collision/CollisionFilter.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `categoryA` | uint | 调用方传入的业务参数。 |
| `maskA` | uint | 调用方传入的业务参数。 |
| `groupA` | short | 调用方传入的业务参数。 |
| `categoryB` | uint | 调用方传入的业务参数。 |
| `maskB` | uint | 调用方传入的业务参数。 |
| `groupB` | short | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `groupA == groupB && groupA != 0`，进入条件分支。
2. 返回 `groupA > 0`.
3. 返回 `(categoryA & maskB) != 0 & (categoryB & maskA) != 0`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ShouldQueryHit

- 签名:

```csharp
public static bool ShouldQueryHit( uint queryCat, uint queryMask, uint shapeCat, uint shapeMask)
```

- 源码位置: [Collision/CollisionFilter.cs:255](../Collision/CollisionFilter.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `queryCat` | uint | 调用方传入的业务参数。 |
| `queryMask` | uint | 调用方传入的业务参数。 |
| `shapeCat` | uint | 调用方传入的业务参数。 |
| `shapeMask` | uint | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `(queryCat & shapeMask) != 0 & (shapeCat & queryMask) != 0`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ShouldCollideConnected

- 签名:

```csharp
public static unsafe bool ShouldCollideConnected( int bodyIndexA, int bodyIndexB, int headJointKeyA, ref JointStore jointStore)
```

- 源码位置: [Collision/CollisionFilter.cs:274](../Collision/CollisionFilter.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyIndexA` | int | 句柄或标识，用于定位存储记录。 |
| `bodyIndexB` | int | 句柄或标识，用于定位存储记录。 |
| `headJointKeyA` | int | 调用方传入的业务参数。 |
| `jointStore` | ref [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 如果满足 `headJointKeyA == -1`，进入条件分支。
2. 返回 `true`.
3. 更新 `int* edgeNext`.
4. 更新 `int* edgeBodies`.
5. 更新 `int* poolTypes`.
6. 更新 `int* poolLocals`.
7. 循环处理 `for (int key = headJointKeyA; key != -1;)`.
8. 更新 `int jid`.
9. 更新 `int edge`.
10. 更新 `int ea`.
11. 更新 `int eb`.
12. 执行 `int other = edge == 0 ? eb : ea;`.
13. 如果满足 `other == bodyIndexB`，进入条件分支。
14. 更新 `JointType jt`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointGlobalFields](JointGlobalFields.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointStore](JointStore.md), [JointType](JointType.md), [JointUserFlags](JointUserFlags.md)
