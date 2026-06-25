# IslandSystem

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 物理管线第 3 步: 岛屿拓扑维护。 Phase 1: MergeAwakeIslands — 实际合并 union-find 标记的 island 链表。 Phase 2: SplitDirtyIslands — DFS 检查 dirty island 连通性, 限量分裂。 执行后 AwakeIslands 列表是稳定的, GatherSystem (#04) 可安全遍历。 Contact 与 Joint 岛图 SoA 分别来自 [ContactStore](ContactStore.md) 与 [JointStore](JointStore.md).GlobalJointBlock (M05)。 主线程执行 (全局拓扑修改不可并行); 性能开销: Merge 正比于合并次数 (通常 &lt;10/帧), Split 每帧最多 4 个 DFS。
- 源码位置:
  - [Systems/IslandSystem.cs:36](../Systems/IslandSystem.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ExtractContactIslandPointers](#extractcontactislandpointers) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ExtractContactIslandPointers](#extractcontactislandpointers) | `prevs` | int* | `out` 参数，方法会在返回前写入结果。 |
| [ExtractContactIslandPointers](#extractcontactislandpointers) | `nexts` | int* | `out` 参数，方法会在返回前写入结果。 |
| [ExtractContactIslandPointers](#extractcontactislandpointers) | `ids` | int* | `out` 参数，方法会在返回前写入结果。 |
| [ExtractJointIslandPointers](#extractjointislandpointers) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ExtractJointIslandPointers](#extractjointislandpointers) | `prevs` | int* | `out` 参数，方法会在返回前写入结果。 |
| [ExtractJointIslandPointers](#extractjointislandpointers) | `nexts` | int* | `out` 参数，方法会在返回前写入结果。 |
| [ExtractJointIslandPointers](#extractjointislandpointers) | `ids` | int* | `out` 参数，方法会在返回前写入结果。 |
| [ExtractEdgeContext](#extractedgecontext) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ExtractEdgeContext](#extractedgecontext) | `ctx` | [IslandEdgeContext](IslandEdgeContext.md) | `out` 参数，方法会在返回前写入结果。 |
| [GetBodyColdPtr](#getbodycoldptr) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 内部引用

[ContactStore](ContactStore.md), [IslandEdgeContext](IslandEdgeContext.md), [JointStore](JointStore.md), [PhysicsWorld](PhysicsWorld.md)

## Execute

- 签名:

```csharp
public static void Execute(ref PhysicsWorld world)
```

- 源码位置: [Systems/IslandSystem.cs:37](../Systems/IslandSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `ref IslandStore islandStore`.
2. 更新 `SideStoreBlock* bodyCold`.
3. 调用 `ExtractContactIslandPointers(...)`.
4. 执行 `out int* contactPrevs, out int* contactNexts, out int* contactIds);`.
5. 调用 `ExtractJointIslandPointers(...)`.
6. 执行 `out int* jointPrevs, out int* jointNexts, out int* jointIds);`.
7. 调用 `IslandGraph.MergeAwakeIslands(...)`.
8. 执行 `contactPrevs, contactNexts, contactIds,`.
9. 执行 `jointPrevs, jointNexts, jointIds);`.
10. 调用 `ExtractEdgeContext(...)`.
11. 调用 `IslandGraph.SplitDirtyIslands(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactFields](ContactFields.md), [ContactStore](ContactStore.md), [IslandEdgeContext](IslandEdgeContext.md), [IslandGraph](IslandGraph.md), [IslandStore](IslandStore.md), [JointGlobalFields](JointGlobalFields.md), [JointStore](JointStore.md), [PhysicsWorld](PhysicsWorld.md)

## ExtractContactIslandPointers

- 签名:

```csharp
private static void ExtractContactIslandPointers(ref PhysicsWorld world, out int* prevs, out int* nexts, out int* ids)
```

- 源码位置: [Systems/IslandSystem.cs:72](../Systems/IslandSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `prevs` | out int* | `out` 参数，方法会在返回前写入结果。 |
| `nexts` | out int* | `out` 参数，方法会在返回前写入结果。 |
| `ids` | out int* | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `prevs`.
2. 更新 `nexts`.
3. 更新 `ids`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactFields](ContactFields.md), [ContactStore](ContactStore.md), [PhysicsWorld](PhysicsWorld.md)

## ExtractJointIslandPointers

- 签名:

```csharp
private static void ExtractJointIslandPointers(ref PhysicsWorld world, out int* prevs, out int* nexts, out int* ids)
```

- 源码位置: [Systems/IslandSystem.cs:84](../Systems/IslandSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `prevs` | out int* | `out` 参数，方法会在返回前写入结果。 |
| `nexts` | out int* | `out` 参数，方法会在返回前写入结果。 |
| `ids` | out int* | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 调用 `JointStore.GetGlobalJointIslandSoA(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[JointStore](JointStore.md), [PhysicsWorld](PhysicsWorld.md)

## ExtractEdgeContext

- 签名:

```csharp
private static void ExtractEdgeContext(ref PhysicsWorld world, out IslandEdgeContext ctx)
```

- 源码位置: [Systems/IslandSystem.cs:95](../Systems/IslandSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `ctx` | out [IslandEdgeContext](IslandEdgeContext.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `ctx`.
2. 更新 `ctx.ContactEdgeBodyIds`.
3. 更新 `ctx.ContactEdgeNextKeys`.
4. 更新 `ctx.ContactIslandPrevs`.
5. 更新 `ctx.ContactIslandNexts`.
6. 更新 `ctx.ContactIslandIds`.
7. 调用 `JointStore.GetGlobalJointEdgeSoA(...)`.
8. 执行 `out ctx.JointEdgeBodyIds, out ctx.JointEdgeNextKeys);`.
9. 调用 `JointStore.GetGlobalJointIslandSoA(...)`.
10. 执行 `out ctx.JointIslandPrevs, out ctx.JointIslandNexts, out ctx.JointIslandIds);`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactFields](ContactFields.md), [ContactStore](ContactStore.md), [IslandEdgeContext](IslandEdgeContext.md), [JointStore](JointStore.md), [PhysicsWorld](PhysicsWorld.md)

## GetBodyColdPtr

- 签名:

```csharp
private static SideStoreBlock* GetBodyColdPtr(ref PhysicsWorld world)
```

- 源码位置: [Systems/IslandSystem.cs:118](../Systems/IslandSystem.cs)
- 返回值: `SideStoreBlock*`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `fixed (SideStoreBlock* ptr`.
2. 返回 `ptr`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)
