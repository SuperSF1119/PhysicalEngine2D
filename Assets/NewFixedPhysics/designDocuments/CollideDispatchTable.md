# CollideDispatchTable

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Blittable 碰撞分发表。存储 12×2 个 Burst 函数指针 (Table + BufferTable)。 fixed long[25] 内部存储 FunctionPointer 的原始 IntPtr, 无 managed 引用, 可安全传入 Burst Job。 [PhysicsWorld](PhysicsWorld.md).Create 时由 [CollideDispatch](CollideDispatch.md).CreateTable() 初始化一次, 随后传入 [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md) / [CCDSystem](CCDSystem.md) / WorldQuery 等。
- 源码位置:
  - [Collision/CollideDispatch.cs:69](../Collision/CollideDispatch.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `N` | int | 数据成员，供类型方法读取或更新。 |
| `TableSize` | int | 数据成员，供类型方法读取或更新。 |
| `_table` | long | 实例状态字段，由类内部方法读写。 |
| `_bufferTable` | long | 标准碰撞函数指针 (IntPtr as long), CCD/WorldQuery 用 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [SetTable](#settable) | `idx` | int | 句柄或标识，用于定位存储记录。 |
| [SetTable](#settable) | `fp` | FunctionPointer<CollideFunc> | 回调、委托或函数指针参数。 |
| [SetBufferTable](#setbuffertable) | `idx` | int | 句柄或标识，用于定位存储记录。 |
| [SetBufferTable](#setbuffertable) | `fp` | FunctionPointer<BufferCollideFunc> | 回调、委托或函数指针参数。 |
| [InvokeTable](#invoketable) | `idx` | int | 句柄或标识，用于定位存储记录。 |
| [InvokeTable](#invoketable) | `a` | [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvokeTable](#invoketable) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvokeTable](#invoketable) | `b` | [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvokeTable](#invoketable) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvokeTable](#invoketable) | `cache` | [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [InvokeBufferTable](#invokebuffertable) | `idx` | int | 句柄或标识，用于定位存储记录。 |
| [InvokeBufferTable](#invokebuffertable) | `geoA` | byte* | 调用方传入的业务参数。 |
| [InvokeBufferTable](#invokebuffertable) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvokeBufferTable](#invokebuffertable) | `geoB` | byte* | 调用方传入的业务参数。 |
| [InvokeBufferTable](#invokebuffertable) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvokeBufferTable](#invokebuffertable) | `cache` | [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 内部引用

[CCDSystem](CCDSystem.md), [CollideDispatch](CollideDispatch.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md), [PhysicsWorld](PhysicsWorld.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## SetTable

Buffer-native 碰撞函数指针 (IntPtr as long), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md) 用

- 签名:

```csharp
internal void SetTable(int idx, FunctionPointer<CollideFunc> fp)
```

- 源码位置: [Collision/CollideDispatch.cs:78](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `idx` | int | 句柄或标识，用于定位存储记录。 |
| `fp` | FunctionPointer<CollideFunc> | 回调、委托或函数指针参数。 |

### 伪代码

1. 更新 `_table[idx]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## SetBufferTable

- 签名:

```csharp
internal void SetBufferTable(int idx, FunctionPointer<BufferCollideFunc> fp)
```

- 源码位置: [Collision/CollideDispatch.cs:88](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `idx` | int | 句柄或标识，用于定位存储记录。 |
| `fp` | FunctionPointer<BufferCollideFunc> | 回调、委托或函数指针参数。 |

### 伪代码

1. 更新 `_bufferTable[idx]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## InvokeTable

- 签名:

```csharp
internal Manifold InvokeTable(int idx, in UnionShape a, in Transform xfA, in UnionShape b, in Transform xfB, ref DistanceCache cache)
```

- 源码位置: [Collision/CollideDispatch.cs:98](../Collision/CollideDispatch.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `idx` | int | 句柄或标识，用于定位存储记录。 |
| `a` | in [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `cache` | ref [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `UnionShape localA`.
2. 更新 `Transform localXfA`.
3. 更新 `UnionShape localB`.
4. 更新 `Transform localXfB`.
5. 更新 `DistanceCache localCache`.
6. 更新 `Manifold manifold`.
7. 调用 `FunctionPointer<CollideFunc>(...)`.
8. 调用 `Invoke(...)`.
9. 更新 `cache`.
10. 返回 `manifold`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## InvokeBufferTable

- 签名:

```csharp
internal Manifold InvokeBufferTable(int idx, byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
```

- 源码位置: [Collision/CollideDispatch.cs:123](../Collision/CollideDispatch.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `idx` | int | 句柄或标识，用于定位存储记录。 |
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `cache` | ref [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `Transform localXfA`.
2. 更新 `Transform localXfB`.
3. 更新 `DistanceCache localCache`.
4. 更新 `Manifold manifold`.
5. 调用 `FunctionPointer<BufferCollideFunc>(...)`.
6. 调用 `Invoke(...)`.
7. 更新 `cache`.
8. 返回 `manifold`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [Transform](Transform.md)
