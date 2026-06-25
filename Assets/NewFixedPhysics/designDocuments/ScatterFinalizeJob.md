# ScatterFinalizeJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: #09 FinalizePositions Scatter Job。将 TGS 求解结果从 SoA 写回 ECS Chunks。 IJobParallelFor 范围 [0, totalBodyCount), 映射到 simIndex [1, totalBodyCount]。 每个 body: ① delta → 新质心 → 质心→原点换算 → [PhysTransform](PhysTransform.md) 写回 ② 速度写回 [PhysMotion](PhysMotion.md) (GravityScale 不变) ③ [PhysForceAccum](PhysForceAccum.md) 清零 ④ ChunkRefitDirtyFlags: 若 |deltaPos|² &gt; HalfMarginSq, Interlocked.Or 标记 Chunk dirty ([BVHRefitSystem](BVHRefitSystem.md).md §3.1, ~5 cycle/body ALU 填充) 线程安全: 不同 simIndex 写不同 entity 的 Chunk Row (不重叠); DirtyFlags 用 Interlocked.Or (同 Chunk 多 body 可并发标记)。
- 源码位置:
  - [Systems/SolverPipeline.cs:602](../Systems/SolverPipeline.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `EntityStore` | EntityStore* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `Archetypes` | Archetype* | EntityStore 指针 (定位 entity → Archetype/Chunk/Row) |
| `TransformBitIndex` | int | Archetype 数组指针 |
| `MotionBitIndex` | int | Archetype 数组指针 |
| `ForceAccumBitIndex` | int | 数据成员，供类型方法读取或更新。 |
| `LocalCenterX` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `LocalCenterY` | long* | BodyCold LocalCenterX SoA (per-entity, Q31.32) |
| `BodyStates` | [BodyStateSoA](BodyStateSoA.md) | BodyCold LocalCenterY SoA (per-entity, Q31.32) |
| `BodySims` | [BodySimSoA](BodySimSoA.md) | 求解器状态 SoA (DeltaPos, Velocity 等) |
| `DirtyFlags` | int* | 求解器 Body 描述 SoA (PosX/Y, RotC/S, SimToEntity 等) |
| `HalfMarginSq` | long | per-Chunk dirty 标记数组 (Interlocked.Or 写入, 全局索引) |
| `ArchChunkBase` | int* | 阈值: (FatMargin/2)² (Q31.32 RawValue), 超过则标记 Chunk dirty |
| `RotationDiagnostics` | [ScatterRotationDiagnosticBuffer](ScatterRotationDiagnosticBuffer.md)* | per-Archetype chunk 偏移表 [ArchetypeCount]。 ArchChunkBase[ai] = archetype ai 的首个 chunk 在 DirtyFlags 中的全局起始偏移; -1 表示该 archetype 无 CompanionSlot (无 shape), 不参与 dirty flag 方案。 全局索引 = ArchChunkBase[archetypeIndex] + chunkIndex (仅 baseOff &gt;= 0 时有效)。 与 [BVHRefitSystem](BVHRefitSystem.md).SchedulePhaseR1 的 GlobalChunkIndex 枚举一致。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `index` | int | 句柄或标识，用于定位存储记录。 |
| [IsScatterRotationSuspicious](#isscatterrotationsuspicious) | `c` | [FP](FP.md) | 调用方传入的业务参数。 |
| [IsScatterRotationSuspicious](#isscatterrotationsuspicious) | `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| [IsScatterRotationSuspicious](#isscatterrotationsuspicious) | `lenSq` | [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `reasonFlags` | int | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `simIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `archetypeIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `chunkIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `row` | int | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `oldRotC` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `oldRotS` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `oldLenSq` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `deltaRotC` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `deltaRotS` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `deltaLenSq` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `composedRotC` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `composedRotS` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `composedLenSq` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `finalRotC` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `finalRotS` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `finalLenSq` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `posX` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `posY` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `deltaPosX` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `deltaPosY` | long | 调用方传入的业务参数。 |
| [RecordScatterRotationDiagnostic](#recordscatterrotationdiagnostic) | `angularVelocity` | long | 调用方传入的业务参数。 |

### 内部引用

[BVHRefitSystem](BVHRefitSystem.md), [BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [FP](FP.md), [PhysForceAccum](PhysForceAccum.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md), [ScatterRotationDiagnosticBuffer](ScatterRotationDiagnosticBuffer.md)

## Execute

per-Archetype chunk 偏移表 [ArchetypeCount]。 ArchChunkBase[ai] = archetype ai 的首个 chunk 在 DirtyFlags 中的全局起始偏移; -1 表示该 archetype 无 CompanionSlot (无 shape), 不参与 dirty flag 方案。 全局索引 = ArchChunkBase[archetypeIndex] + chunkIndex (仅 baseOff &gt;= 0 时有效)。 与 [BVHRefitSystem](BVHRefitSystem.md).SchedulePhaseR1 的 GlobalChunkIndex 枚举一致。

- 签名:

```csharp
public void Execute(int index)
```

- 源码位置: [Systems/SolverPipeline.cs:642](../Systems/SolverPipeline.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int simIndex`.
2. 更新 `int entityIndex`.
3. 如果满足 `entityIndex < 0`，进入条件分支。
4. 更新 `EntityInfo* info`.
5. 更新 `Archetype* arch`.
6. 更新 `byte* chunkBuf`.
7. 更新 `int row`.
8. 更新 `long dx`.
9. 更新 `long dy`.
10. 更新 `FP cx`.
11. 更新 `FP cy`.
12. 更新 `FP oldC`.
13. 更新 `FP oldS`.
14. 更新 `FP dC`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BVHRefitSystem](BVHRefitSystem.md), [FMath](FMath.md), [FP](FP.md), [PhysForceAccum](PhysForceAccum.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md), [Rot](Rot.md), [ScatterRotationDiagnostics](ScatterRotationDiagnostics.md)

## IsScatterRotationSuspicious

- 签名:

```csharp
static bool IsScatterRotationSuspicious(FP c, FP s, out FP lenSq)
```

- 源码位置: [Systems/SolverPipeline.cs:788](../Systems/SolverPipeline.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `c` | [FP](FP.md) | 调用方传入的业务参数。 |
| `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| `lenSq` | out [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `lenSq`.
2. 更新 `FP diff`.
3. 返回 `diff > FP.EN2`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## RecordScatterRotationDiagnostic

- 签名:

```csharp
void RecordScatterRotationDiagnostic( int reasonFlags, int entityIndex, int simIndex, int archetypeIndex, int chunkIndex, int row, long oldRotC, long oldRotS, long oldLenSq, long deltaRotC, long deltaRotS, long deltaLenSq, long composedRotC, long composedRotS, long composedLenSq, long finalRotC, long finalRotS, long finalLenSq, long posX, long posY, long deltaPosX, long deltaPosY, long angularVelocity)
```

- 源码位置: [Systems/SolverPipeline.cs:795](../Systems/SolverPipeline.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `reasonFlags` | int | 调用方传入的业务参数。 |
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `simIndex` | int | 句柄或标识，用于定位存储记录。 |
| `archetypeIndex` | int | 句柄或标识，用于定位存储记录。 |
| `chunkIndex` | int | 句柄或标识，用于定位存储记录。 |
| `row` | int | 调用方传入的业务参数。 |
| `oldRotC` | long | 调用方传入的业务参数。 |
| `oldRotS` | long | 调用方传入的业务参数。 |
| `oldLenSq` | long | 调用方传入的业务参数。 |
| `deltaRotC` | long | 调用方传入的业务参数。 |
| `deltaRotS` | long | 调用方传入的业务参数。 |
| `deltaLenSq` | long | 调用方传入的业务参数。 |
| `composedRotC` | long | 调用方传入的业务参数。 |
| `composedRotS` | long | 调用方传入的业务参数。 |
| `composedLenSq` | long | 调用方传入的业务参数。 |
| `finalRotC` | long | 调用方传入的业务参数。 |
| `finalRotS` | long | 调用方传入的业务参数。 |
| `finalLenSq` | long | 调用方传入的业务参数。 |
| `posX` | long | 调用方传入的业务参数。 |
| `posY` | long | 调用方传入的业务参数。 |
| `deltaPosX` | long | 调用方传入的业务参数。 |
| `deltaPosY` | long | 调用方传入的业务参数。 |
| `angularVelocity` | long | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `RotationDiagnostics == null`，进入条件分支。
2. 返回 `void`.
3. 更新 `int index`.
4. 如果满足 `index >= RotationDiagnostics->Capacity`，进入条件分支。
5. 调用 `Interlocked.Increment(...)`.
6. 返回 `void`.
7. 更新 `RotationDiagnostics->Records[index]`.
8. 更新 `ReasonFlags`.
9. 更新 `EntityIndex`.
10. 更新 `SimIndex`.
11. 更新 `ArchetypeIndex`.
12. 更新 `ChunkIndex`.
13. 更新 `Row`.
14. 更新 `OldRotC`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ScatterRotationDiagnosticRecord](ScatterRotationDiagnosticRecord.md)
