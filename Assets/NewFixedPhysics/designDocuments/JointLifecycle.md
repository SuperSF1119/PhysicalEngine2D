# JointLifecycle

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 关节生命周期 API (创建/销毁)。主线程调用。 功能: M05 — 七种关节创建 + 。
- 源码位置:
  - [Joints/JointLifecycle.cs:240](../Joints/JointLifecycle.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [TryReadPhysTransform](#tryreadphystransform) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [TryReadPhysTransform](#tryreadphystransform) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [TryReadPhysTransform](#tryreadphystransform) | `pos` | [FVector2](FVector2.md) | `out` 参数，方法会在返回前写入结果。 |
| [TryReadPhysTransform](#tryreadphystransform) | `rot` | [Rot](Rot.md) | `out` 参数，方法会在返回前写入结果。 |
| [ReadLocalCenter](#readlocalcenter) | `cold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [ReadLocalCenter](#readlocalcenter) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [WorldAnchorFromLocal](#worldanchorfromlocal) | `cold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [WorldAnchorFromLocal](#worldanchorfromlocal) | `entity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [WorldAnchorFromLocal](#worldanchorfromlocal) | `pos` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [WorldAnchorFromLocal](#worldanchorfromlocal) | `rot` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [WorldAnchorFromLocal](#worldanchorfromlocal) | `lax` | [FP](FP.md) | 调用方传入的业务参数。 |
| [WorldAnchorFromLocal](#worldanchorfromlocal) | `lay` | [FP](FP.md) | 调用方传入的业务参数。 |
| [PreCheckNoCollideCapacity](#prechecknocollidecapacity) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PreCheckNoCollideCapacity](#prechecknocollidecapacity) | `ea` | int | 调用方传入的业务参数。 |
| [PreCheckNoCollideCapacity](#prechecknocollidecapacity) | `eb` | int | 调用方传入的业务参数。 |
| [PreCheckNoCollideCapacity](#prechecknocollidecapacity) | `collideConnected` | bool | 调用方传入的业务参数。 |
| [AttachJointToIslandAndBodies](#attachjointtoislandandbodies) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [AttachJointToIslandAndBodies](#attachjointtoislandandbodies) | `gid` | int | 句柄或标识，用于定位存储记录。 |
| [AttachJointToIslandAndBodies](#attachjointtoislandandbodies) | `ea` | int | 调用方传入的业务参数。 |
| [AttachJointToIslandAndBodies](#attachjointtoislandandbodies) | `eb` | int | 调用方传入的业务参数。 |
| [AttachJointToIslandAndBodies](#attachjointtoislandandbodies) | `collideConnected` | bool | 调用方传入的业务参数。 |
| [AttachJointToIslandAndBodies](#attachjointtoislandandbodies) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [AttachJointToIslandAndBodies](#attachjointtoislandandbodies) | `local` | int | 调用方传入的业务参数。 |
| [TryAllocateJointRow](#tryallocatejointrow) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [TryAllocateJointRow](#tryallocatejointrow) | `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [TryAllocateJointRow](#tryallocatejointrow) | `ea` | int | 调用方传入的业务参数。 |
| [TryAllocateJointRow](#tryallocatejointrow) | `eb` | int | 调用方传入的业务参数。 |
| [TryAllocateJointRow](#tryallocatejointrow) | `hA` | [BodyHandle](BodyHandle.md) | 调用方传入的业务参数。 |
| [TryAllocateJointRow](#tryallocatejointrow) | `hB` | [BodyHandle](BodyHandle.md) | 调用方传入的业务参数。 |
| [TryAllocateJointRow](#tryallocatejointrow) | `collideConnected` | bool | 调用方传入的业务参数。 |
| [TryAllocateJointRow](#tryallocatejointrow) | `gid` | int | `out` 参数，方法会在返回前写入结果。 |
| [TryAllocateJointRow](#tryallocatejointrow) | `local` | int | `out` 参数，方法会在返回前写入结果。 |
| [TryAllocateJointRow](#tryallocatejointrow) | `pool` | SideStoreBlock* | `out` 参数，方法会在返回前写入结果。 |
| [TryAllocateMouseJointRow](#tryallocatemousejointrow) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [TryAllocateMouseJointRow](#tryallocatemousejointrow) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [TryAllocateMouseJointRow](#tryallocatemousejointrow) | `bodyB` | [BodyHandle](BodyHandle.md) | 调用方传入的业务参数。 |
| [TryAllocateMouseJointRow](#tryallocatemousejointrow) | `gid` | int | `out` 参数，方法会在返回前写入结果。 |
| [TryAllocateMouseJointRow](#tryallocatemousejointrow) | `local` | int | `out` 参数，方法会在返回前写入结果。 |
| [TryAllocateMouseJointRow](#tryallocatemousejointrow) | `pool` | SideStoreBlock* | `out` 参数，方法会在返回前写入结果。 |
| [CreateDistanceJoint](#createdistancejoint) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CreateDistanceJoint](#createdistancejoint) | `desc` | [DistanceJointCreateDesc](DistanceJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateRevoluteJoint](#createrevolutejoint) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CreateRevoluteJoint](#createrevolutejoint) | `desc` | [RevoluteJointCreateDesc](RevoluteJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreatePrismaticJoint](#createprismaticjoint) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CreatePrismaticJoint](#createprismaticjoint) | `desc` | [PrismaticJointCreateDesc](PrismaticJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateWeldJoint](#createweldjoint) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CreateWeldJoint](#createweldjoint) | `desc` | [WeldJointCreateDesc](WeldJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateWheelJoint](#createwheeljoint) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CreateWheelJoint](#createwheeljoint) | `desc` | [WheelJointCreateDesc](WheelJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateMotorJoint](#createmotorjoint) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CreateMotorJoint](#createmotorjoint) | `desc` | [MotorJointCreateDesc](MotorJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateMouseJoint](#createmousejoint) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CreateMouseJoint](#createmousejoint) | `desc` | [MouseJointCreateDesc](MouseJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [DestroyJoint](#destroyjoint) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [DestroyJoint](#destroyjoint) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |

### 内部引用

[BodyHandle](BodyHandle.md), [DistanceJointCreateDesc](DistanceJointCreateDesc.md), [FP](FP.md), [FVector2](FVector2.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [MotorJointCreateDesc](MotorJointCreateDesc.md), [MouseJointCreateDesc](MouseJointCreateDesc.md), [PhysicsWorld](PhysicsWorld.md), [PrismaticJointCreateDesc](PrismaticJointCreateDesc.md), [RevoluteJointCreateDesc](RevoluteJointCreateDesc.md), [Rot](Rot.md), [WeldJointCreateDesc](WeldJointCreateDesc.md), [WheelJointCreateDesc](WheelJointCreateDesc.md)

## TryReadPhysTransform

- 签名:

```csharp
static bool TryReadPhysTransform(ref PhysicsWorld world, int entityIndex, out FVector2 pos, out Rot rot)
```

- 源码位置: [Joints/JointLifecycle.cs:241](../Joints/JointLifecycle.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `pos` | out [FVector2](FVector2.md) | `out` 参数，方法会在返回前写入结果。 |
| `rot` | out [Rot](Rot.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `pos`.
2. 更新 `rot`.
3. 如果满足 `entityIndex <= 0`，进入条件分支。
4. 更新 `EntityStore* es`.
5. 更新 `Archetype* archs`.
6. 更新 `EntityInfo* info`.
7. 如果满足 `info->ArchetypeIndex < 0`，进入条件分支。
8. 更新 `Archetype* arch`.
9. 更新 `int transformBitIndex`.
10. 如果满足 `!arch->Signature.Has(transformBitIndex)`，进入条件分支。
11. 更新 `byte* chunkBuf`.
12. 更新 `int row`.
13. 更新 `int xfLocal`.
14. 更新 `int xfField`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [PhysicsWorld](PhysicsWorld.md), [Rot](Rot.md)

## ReadLocalCenter

- 签名:

```csharp
static FVector2 ReadLocalCenter(SideStoreBlock* cold, int entityIndex)
```

- 源码位置: [Joints/JointLifecycle.cs:274](../Joints/JointLifecycle.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `FP lcx`.
2. 更新 `FP lcy`.
3. 返回 `new FVector2(lcx, lcy)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [FP](FP.md), [FVector2](FVector2.md)

## WorldAnchorFromLocal

- 签名:

```csharp
static FVector2 WorldAnchorFromLocal(SideStoreBlock* cold, int entity, FVector2 pos, Rot rot, FP lax, FP lay)
```

- 源码位置: [Joints/JointLifecycle.cs:285](../Joints/JointLifecycle.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `entity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `pos` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `rot` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `lax` | [FP](FP.md) | 调用方传入的业务参数。 |
| `lay` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FVector2 lc`.
2. 更新 `FVector2 local`.
3. 返回 `pos + FMath.RotateVector(rot, local)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md)

## PreCheckNoCollideCapacity

- 签名:

```csharp
static bool PreCheckNoCollideCapacity(ref PhysicsWorld world, int ea, int eb, bool collideConnected)
```

- 源码位置: [Joints/JointLifecycle.cs:296](../Joints/JointLifecycle.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `ea` | int | 调用方传入的业务参数。 |
| `eb` | int | 调用方传入的业务参数。 |
| `collideConnected` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `collideConnected`，进入条件分支。
2. 更新 `fixed (SideStoreBlock* bc`.
3. 返回 `JointTopology.CanSuppressCollision(bc, ref world.JointStore, ea, eb)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointStore](JointStore.md), [JointTopology](JointTopology.md), [PhysicsWorld](PhysicsWorld.md)

## AttachJointToIslandAndBodies

- 签名:

```csharp
static void AttachJointToIslandAndBodies(ref PhysicsWorld world, int gid, int ea, int eb, bool collideConnected, SideStoreBlock* pool, int local)
```

- 源码位置: [Joints/JointLifecycle.cs:315](../Joints/JointLifecycle.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `gid` | int | 句柄或标识，用于定位存储记录。 |
| `ea` | int | 调用方传入的业务参数。 |
| `eb` | int | 调用方传入的业务参数。 |
| `collideConnected` | bool | 调用方传入的业务参数。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `local` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `fixed (SideStoreBlock* bc`.
2. 更新 `int* islandIdArr`.
3. 更新 `int ia`.
4. 更新 `int ib`.
5. 调用 `JointStore.GetGlobalJointIslandSoA(...)`.
6. 执行 `out int* jPrev, out int* jNext, out int* jIsland);`.
7. 如果满足 `ia != IslandConstants.NullIndex && ib != IslandConstants.NullIndex`，进入条件分支。
8. 更新 `int ra`.
9. 更新 `int rb`.
10. 如果满足 `ra != rb`，进入条件分支。
11. 调用 `world.IslandStore.UnionIslands(...)`.
12. 调用 `world.IslandStore.LinkJoint(...)`.
13. 更新 `else if (ia !`.
14. 调用 `world.IslandStore.LinkJoint(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [IslandConstants](IslandConstants.md), [IslandStore](IslandStore.md), [JointStore](JointStore.md), [JointTopology](JointTopology.md), [PhysicsWorld](PhysicsWorld.md)

## TryAllocateJointRow

- 签名:

```csharp
static bool TryAllocateJointRow(ref PhysicsWorld world, JointType type, int ea, int eb, BodyHandle hA, BodyHandle hB, bool collideConnected, out int gid, out int local, out SideStoreBlock* pool)
```

- 源码位置: [Joints/JointLifecycle.cs:362](../Joints/JointLifecycle.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `ea` | int | 调用方传入的业务参数。 |
| `eb` | int | 调用方传入的业务参数。 |
| `hA` | [BodyHandle](BodyHandle.md) | 调用方传入的业务参数。 |
| `hB` | [BodyHandle](BodyHandle.md) | 调用方传入的业务参数。 |
| `collideConnected` | bool | 调用方传入的业务参数。 |
| `gid` | out int | `out` 参数，方法会在返回前写入结果。 |
| `local` | out int | `out` 参数，方法会在返回前写入结果。 |
| `pool` | out SideStoreBlock* | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `gid`.
2. 更新 `local`.
3. 更新 `pool`.
4. 如果满足 `!hA.IsValid || !hB.IsValid`，进入条件分支。
5. 更新 `byte worldIdx`.
6. 如果满足 `hA.WorldIndex != worldIdx || hB.WorldIndex != worldIdx`，进入条件分支。
7. 如果满足 `!world.EntityStorePtr->IsAlive(hA.Entity`，进入条件分支。
8. 调用 `IsAlive(...)`.
9. 返回 `false`.
10. 如果满足 `!PreCheckNoCollideCapacity(ref world, ea, eb, collideConnected)`，进入条件分支。
11. 返回 `false`.
12. 更新 `gid`.
13. 如果满足 `gid < 0`，进入条件分支。
14. 更新 `pool`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyHandle](BodyHandle.md), [JointGlobalFields](JointGlobalFields.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointStore](JointStore.md), [JointType](JointType.md), [JointUserFlags](JointUserFlags.md), [PhysicsWorld](PhysicsWorld.md)

## TryAllocateMouseJointRow

- 签名:

```csharp
static bool TryAllocateMouseJointRow(ref PhysicsWorld world, int entityB, BodyHandle bodyB, out int gid, out int local, out SideStoreBlock* pool)
```

- 源码位置: [Joints/JointLifecycle.cs:424](../Joints/JointLifecycle.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `bodyB` | [BodyHandle](BodyHandle.md) | 调用方传入的业务参数。 |
| `gid` | out int | `out` 参数，方法会在返回前写入结果。 |
| `local` | out int | `out` 参数，方法会在返回前写入结果。 |
| `pool` | out SideStoreBlock* | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `gid`.
2. 更新 `local`.
3. 更新 `pool`.
4. 如果满足 `!bodyB.IsValid || entityB <= 0`，进入条件分支。
5. 如果满足 `bodyB.WorldIndex != world.Settings.WorldIndex`，进入条件分支。
6. 如果满足 `!world.EntityStorePtr->IsAlive(bodyB.Entity)`，进入条件分支。
7. 更新 `gid`.
8. 如果满足 `gid < 0`，进入条件分支。
9. 更新 `pool`.
10. 更新 `local`.
11. 如果满足 `local < 0`，进入条件分支。
12. 调用 `JointStore.FreeGlobalJointId(...)`.
13. 更新 `gid`.
14. 返回 `false`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyHandle](BodyHandle.md), [JointGlobalFields](JointGlobalFields.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointStore](JointStore.md), [JointType](JointType.md), [JointUserFlags](JointUserFlags.md), [PhysicsWorld](PhysicsWorld.md)

## CreateDistanceJoint

- 签名:

```csharp
public static JointHandle CreateDistanceJoint(ref PhysicsWorld world, in DistanceJointCreateDesc desc)
```

- 源码位置: [Joints/JointLifecycle.cs:476](../Joints/JointLifecycle.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `desc` | in [DistanceJointCreateDesc](DistanceJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int ea`.
2. 更新 `int eb`.
3. 如果满足 `if (!TryAllocateJointRow(ref world, JointType.Distance, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,`，进入条件分支。
4. 执行 `out int gid, out int local, out SideStoreBlock* pool))`.
5. 返回 `JointHandle.Null`.
6. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorAX))[local]`.
7. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorAY))[local]`.
8. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorBX))[local]`.
9. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorBY))[local]`.
10. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.Length))[local]`.
11. 更新 `FP minL`.
12. 更新 `FP maxL`.
13. 如果满足 `desc.EnableLimit && minL > maxL`，进入条件分支。
14. 更新 `FP t`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceJointColumns](DistanceJointColumns.md), [DistanceJointConfig](DistanceJointConfig.md), [DistanceJointCreateDesc](DistanceJointCreateDesc.md), [FP](FP.md), [JointHandle](JointHandle.md), [JointStore](JointStore.md), [JointType](JointType.md), [PhysicsWorld](PhysicsWorld.md)

## CreateRevoluteJoint

- 签名:

```csharp
public static JointHandle CreateRevoluteJoint(ref PhysicsWorld world, in RevoluteJointCreateDesc desc)
```

- 源码位置: [Joints/JointLifecycle.cs:522](../Joints/JointLifecycle.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `desc` | in [RevoluteJointCreateDesc](RevoluteJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int ea`.
2. 更新 `int eb`.
3. 如果满足 `if (!TryAllocateJointRow(ref world, JointType.Revolute, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,`，进入条件分支。
4. 执行 `out int gid, out int local, out SideStoreBlock* pool))`.
5. 返回 `JointHandle.Null`.
6. 更新 `FP refAng`.
7. 如果满足 `if (desc.LockCurrentAngle`，进入条件分支。
8. 调用 `TryReadPhysTransform(...)`.
9. 调用 `TryReadPhysTransform(...)`.
10. 更新 `refAng`.
11. 更新 `((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorAX))[local]`.
12. 更新 `((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorAY))[local]`.
13. 更新 `((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorBX))[local]`.
14. 更新 `((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorBY))[local]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FMath](FMath.md), [FP](FP.md), [JointHandle](JointHandle.md), [JointStore](JointStore.md), [JointType](JointType.md), [PhysicsWorld](PhysicsWorld.md), [RevoluteJointColumns](RevoluteJointColumns.md), [RevoluteJointCreateDesc](RevoluteJointCreateDesc.md), [Rot](Rot.md)

## CreatePrismaticJoint

- 签名:

```csharp
public static JointHandle CreatePrismaticJoint(ref PhysicsWorld world, in PrismaticJointCreateDesc desc)
```

- 源码位置: [Joints/JointLifecycle.cs:579](../Joints/JointLifecycle.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `desc` | in [PrismaticJointCreateDesc](PrismaticJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int ea`.
2. 更新 `int eb`.
3. 如果满足 `if (!TryAllocateJointRow(ref world, JointType.Prismatic, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,`，进入条件分支。
4. 执行 `out int gid, out int local, out SideStoreBlock* pool))`.
5. 返回 `JointHandle.Null`.
6. 更新 `FVector2 ax`.
7. 更新 `ax`.
8. 如果满足 `ax.LengthSquared() < FP.FromFloat(1e-16f)`，进入条件分支。
9. 更新 `ax`.
10. 更新 `FP refAng`.
11. 如果满足 `if (desc.LockCurrentAngle`，进入条件分支。
12. 调用 `TryReadPhysTransform(...)`.
13. 调用 `TryReadPhysTransform(...)`.
14. 更新 `refAng`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [JointHandle](JointHandle.md), [JointStore](JointStore.md), [JointType](JointType.md), [PhysicsWorld](PhysicsWorld.md), [PrismaticJointColumns](PrismaticJointColumns.md), [PrismaticJointCreateDesc](PrismaticJointCreateDesc.md), [Rot](Rot.md)

## CreateWeldJoint

- 签名:

```csharp
public static JointHandle CreateWeldJoint(ref PhysicsWorld world, in WeldJointCreateDesc desc)
```

- 源码位置: [Joints/JointLifecycle.cs:638](../Joints/JointLifecycle.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `desc` | in [WeldJointCreateDesc](WeldJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int ea`.
2. 更新 `int eb`.
3. 如果满足 `if (!TryAllocateJointRow(ref world, JointType.Weld, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,`，进入条件分支。
4. 执行 `out int gid, out int local, out SideStoreBlock* pool))`.
5. 返回 `JointHandle.Null`.
6. 更新 `fixed (SideStoreBlock* cold`.
7. 如果满足 `!TryReadPhysTransform(ref world, ea, out FVector2 pa, out Rot ra`，进入条件分支。
8. 调用 `TryReadPhysTransform(...)`.
9. 调用 `Free(...)`.
10. 调用 `JointStore.FreeGlobalJointId(...)`.
11. 返回 `JointHandle.Null`.
12. 更新 `FP refAngle`.
13. 更新 `((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorAX))[local]`.
14. 更新 `((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorAY))[local]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [JointHandle](JointHandle.md), [JointStore](JointStore.md), [JointType](JointType.md), [PhysicsWorld](PhysicsWorld.md), [Rot](Rot.md), [WeldJointColumns](WeldJointColumns.md), [WeldJointCreateDesc](WeldJointCreateDesc.md)

## CreateWheelJoint

- 签名:

```csharp
public static JointHandle CreateWheelJoint(ref PhysicsWorld world, in WheelJointCreateDesc desc)
```

- 源码位置: [Joints/JointLifecycle.cs:681](../Joints/JointLifecycle.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `desc` | in [WheelJointCreateDesc](WheelJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int ea`.
2. 更新 `int eb`.
3. 如果满足 `if (!TryAllocateJointRow(ref world, JointType.Wheel, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,`，进入条件分支。
4. 执行 `out int gid, out int local, out SideStoreBlock* pool))`.
5. 返回 `JointHandle.Null`.
6. 更新 `FVector2 sax`.
7. 更新 `sax`.
8. 如果满足 `sax.LengthSquared() < FP.FromFloat(1e-16f)`，进入条件分支。
9. 更新 `sax`.
10. 更新 `((long*)pool->GetArrayRaw(WheelJointColumns.LocalSuspensionAxisX))[local]`.
11. 更新 `((long*)pool->GetArrayRaw(WheelJointColumns.LocalSuspensionAxisY))[local]`.
12. 更新 `((long*)pool->GetArrayRaw(WheelJointColumns.LocalAnchorAX))[local]`.
13. 更新 `((long*)pool->GetArrayRaw(WheelJointColumns.LocalAnchorAY))[local]`.
14. 更新 `((long*)pool->GetArrayRaw(WheelJointColumns.LocalAnchorBX))[local]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [JointHandle](JointHandle.md), [JointStore](JointStore.md), [JointType](JointType.md), [PhysicsWorld](PhysicsWorld.md), [WheelJointColumns](WheelJointColumns.md), [WheelJointCreateDesc](WheelJointCreateDesc.md)

## CreateMotorJoint

- 签名:

```csharp
public static JointHandle CreateMotorJoint(ref PhysicsWorld world, in MotorJointCreateDesc desc)
```

- 源码位置: [Joints/JointLifecycle.cs:733](../Joints/JointLifecycle.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `desc` | in [MotorJointCreateDesc](MotorJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int ea`.
2. 更新 `int eb`.
3. 如果满足 `if (!TryAllocateJointRow(ref world, JointType.Motor, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,`，进入条件分支。
4. 执行 `out int gid, out int local, out SideStoreBlock* pool))`.
5. 返回 `JointHandle.Null`.
6. 更新 `((long*)pool->GetArrayRaw(MotorJointColumns.LinearOffsetX))[local]`.
7. 更新 `((long*)pool->GetArrayRaw(MotorJointColumns.LinearOffsetY))[local]`.
8. 更新 `((long*)pool->GetArrayRaw(MotorJointColumns.AngularOffset))[local]`.
9. 更新 `((long*)pool->GetArrayRaw(MotorJointColumns.MaxForce))[local]`.
10. 更新 `((long*)pool->GetArrayRaw(MotorJointColumns.MaxTorque))[local]`.
11. 更新 `((long*)pool->GetArrayRaw(MotorJointColumns.CorrectionFactor))[local]`.
12. 更新 `((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseX))[local]`.
13. 更新 `((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseY))[local]`.
14. 更新 `((long*)pool->GetArrayRaw(MotorJointColumns.AngularImpulse))[local]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointHandle](JointHandle.md), [JointStore](JointStore.md), [JointType](JointType.md), [MotorJointColumns](MotorJointColumns.md), [MotorJointCreateDesc](MotorJointCreateDesc.md), [PhysicsWorld](PhysicsWorld.md)

## CreateMouseJoint

- 签名:

```csharp
public static JointHandle CreateMouseJoint(ref PhysicsWorld world, in MouseJointCreateDesc desc)
```

- 源码位置: [Joints/JointLifecycle.cs:760](../Joints/JointLifecycle.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `desc` | in [MouseJointCreateDesc](MouseJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int eb`.
2. 如果满足 `!TryAllocateMouseJointRow(ref world, eb, desc.BodyB, out int gid, out int local, out SideStoreBlock* pool)`，进入条件分支。
3. 返回 `JointHandle.Null`.
4. 更新 `((long*)pool->GetArrayRaw(MouseJointColumns.TargetWorldX))[local]`.
5. 更新 `((long*)pool->GetArrayRaw(MouseJointColumns.TargetWorldY))[local]`.
6. 更新 `((long*)pool->GetArrayRaw(MouseJointColumns.LocalAnchorBX))[local]`.
7. 更新 `((long*)pool->GetArrayRaw(MouseJointColumns.LocalAnchorBY))[local]`.
8. 更新 `((long*)pool->GetArrayRaw(MouseJointColumns.Hertz))[local]`.
9. 更新 `((long*)pool->GetArrayRaw(MouseJointColumns.DampingRatio))[local]`.
10. 更新 `((long*)pool->GetArrayRaw(MouseJointColumns.MaxForce))[local]`.
11. 更新 `((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseX))[local]`.
12. 更新 `((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseY))[local]`.
13. 更新 `((long*)pool->GetArrayRaw(MouseJointColumns.AngularImpulse))[local]`.
14. 调用 `AttachJointToIslandAndBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointHandle](JointHandle.md), [JointStore](JointStore.md), [JointType](JointType.md), [MouseJointColumns](MouseJointColumns.md), [MouseJointCreateDesc](MouseJointCreateDesc.md), [PhysicsWorld](PhysicsWorld.md)

## DestroyJoint

- 签名:

```csharp
public static bool DestroyJoint(ref PhysicsWorld world, JointHandle handle)
```

- 源码位置: [Joints/JointLifecycle.cs:786](../Joints/JointLifecycle.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `!JointStore.TryResolveJoint(ref world.JointStore, handle, out JointType type, out int local)`，进入条件分支。
2. 返回 `false`.
3. 更新 `SideStoreBlock* pool`.
4. 更新 `int gid`.
5. 更新 `int ea`.
6. 更新 `int eb`.
7. 调用 `JointStore.RemoveJointFromAwakeDenseList(...)`.
8. 调用 `JointStore.GetGlobalJointIslandSoA(...)`.
9. 执行 `out int* jPrev, out int* jNext, out int* jIsland);`.
10. 更新 `int isl`.
11. 如果满足 `isl != IslandConstants.NullIndex`，进入条件分支。
12. 调用 `world.IslandStore.UnlinkJoint(...)`.
13. 调用 `world.IslandStore.MarkDirty(...)`.
14. 更新 `fixed (SideStoreBlock* bc`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[IslandConstants](IslandConstants.md), [IslandStore](IslandStore.md), [JointHandle](JointHandle.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointStore](JointStore.md), [JointTopology](JointTopology.md), [JointType](JointType.md), [JointUserFlags](JointUserFlags.md), [PhysicsWorld](PhysicsWorld.md)
