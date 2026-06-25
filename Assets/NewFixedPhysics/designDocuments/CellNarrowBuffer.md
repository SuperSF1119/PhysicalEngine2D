# CellNarrowBuffer

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 单个 Cell 的 NarrowPhase 预收集缓冲区。 去重 Shape 数据 (DD/DS 共享) + 候选对索引 (DD/DS 分离)。 生命周期: Phase B 写入 → 可选 Overflow Retry → NarrowPhase 读取 → 帧结束 Reset。 ~6-8KB/Cell, 完全驻留 L1 (64KB)。 对应文档: Docs/Modules/M02/TransientNarrowPhaseBuffer.md §CellNarrowBuffer
- 源码位置:
  - [BroadPhase/TransientNarrowPhaseBuffers.cs:77](../BroadPhase/TransientNarrowPhaseBuffers.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ShapeTypes` | byte* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `GeometryBlobs` | byte* | 形状类型 [MaxShapes × 1B]: [ShapeType](ShapeType.md) 枚举值 |
| `TransformPosX` | long* | 几何数据 [MaxShapes × MaxGeoSize]: 从 InChunk *Geo_N 直接复制。 按 MaxGeoSize 步长存储, 每 Shape 偏移 = idx * MaxGeoSize。 |
| `TransformPosY` | long* | 世界变换 Position.X [MaxShapes × 8B]: 从 [PhysTransform](PhysTransform.md) 复制 |
| `TransformRotC` | long* | 世界变换 Position.Y [MaxShapes × 8B] |
| `TransformRotS` | long* | 世界变换 Rotation.Cos [MaxShapes × 8B] |
| `FilterCategory` | uint* | 世界变换 Rotation.Sin [MaxShapes × 8B] |
| `FilterMask` | uint* | 碰撞过滤 Category [MaxShapes × 4B]: 从 ShapeBP_N.CategoryBits |
| `FilterGroup` | short* | 碰撞过滤 Mask [MaxShapes × 4B] |
| `MaterialFriction` | long* | 碰撞过滤 GroupIndex [MaxShapes × 2B] |
| `MaterialRestitution` | long* | 材质摩擦系数 [MaxShapes × 8B]: 从 ShapeMat_N.Friction |
| `ShapeFlags` | byte* | 材质恢复系数 [MaxShapes × 8B] |
| `BodyIndices` | int* | Shape 标志位 [MaxShapes × 1B]: 从 ShapeBP_N.Flags |
| `OrigPackedShapeIds` | int* | Body Entity 索引 [MaxShapes × 4B]: 从 PackedShapeId 解包 |
| `AnchorCells` | ushort* | 原始 PackedShapeId [MaxShapes × 4B]: EntityIndex(24) \| SlotIndex(8), 用于 ContactKey 回溯 |
| `NoCollideBodyIds` | int4* | AnchorCell [MaxShapes × 2B]: Shape 的 FatAABB min corner 所在 Cell 索引, 用于 Phase B 去重 |
| `DDPairA` | ushort* | 每 Body 的 "禁止碰撞" Body 列表 [MaxShapes × 16B]: int4 (4 个 Body 索引)。 来源: BodyColdData.NoCollideBodyIds ([JointStore](JointStore.md) 维护)。 未使用 slot 填充 -1 (永不匹配), 用于 ShouldCollideFullFromBuffer SIMD 比较。 |
| `DDPairB` | ushort* | DD 候选对 Shape A 的 Buffer 内索引 [MaxPairs]: ushort |
| `DDPairCount` | int | DD 候选对 Shape B 的 Buffer 内索引 [MaxPairs] |
| `DSPairA` | ushort* | DD 候选对数量 |
| `DSPairB` | ushort* | DS 候选对 Shape A 的 Buffer 内索引 [MaxPairs]: ushort (Dynamic 侧) |
| `DSPairCount` | int | DS 候选对 Shape B 的 Buffer 内索引 [MaxPairs]: ushort (Static 侧) |
| `UniqueCount` | int | DS 候选对数量 |
| `TotalPairCount` | int | 当前去重 Shape 数量 |
| `OverflowFlag` | bool | 数据成员，供类型方法读取或更新。 |
| `OverflowReasonFlags` | int | 溢出标记。UniqueCount、TotalPairCount 或 BVH Query 结果超出容量时置 true。 溢出 Cell 由 [BroadPhaseSystem](BroadPhaseSystem.md) 同帧 Resize + Retry, 保证零候选对丢失。 |
| `LastQueryResultCount` | int | 数据成员，供类型方法读取或更新。 |
| `LastGatherFailureReason` | int | 数据成员，供类型方法读取或更新。 |
| `LastGatherFailureStage` | int | 数据成员，供类型方法读取或更新。 |
| `LastGatherFailurePackedShapeId` | int | 数据成员，供类型方法读取或更新。 |
| `LastGatherFailureEntityIndex` | int | 数据成员，供类型方法读取或更新。 |
| `LastGatherFailureShapeSlot` | int | 数据成员，供类型方法读取或更新。 |
| `LastGatherFailureUniqueCount` | int | 数据成员，供类型方法读取或更新。 |
| `LastGatherFailureMaxShapes` | int | 数据成员，供类型方法读取或更新。 |
| `QueryResultsBuf` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `QueryResultsCap` | int | BVH Query 结果缓冲区 [QueryResultsCap × 4B]: 存放 proxyId / nodeId |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [MarkOverflow](#markoverflow) | `reasonFlag` | int | 调用方传入的业务参数。 |
| [MarkGatherFailure](#markgatherfailure) | `reason` | int | 调用方传入的业务参数。 |
| [MarkGatherFailure](#markgatherfailure) | `stage` | int | 调用方传入的业务参数。 |
| [MarkGatherFailure](#markgatherfailure) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [MarkGatherFailure](#markgatherfailure) | `maxShapes` | int | 数量、容量或边界参数。 |
| [MarkQueryOverflow](#markqueryoverflow) | `queryResultCount` | int | 数量、容量或边界参数。 |
| [Reset](#reset) | 无 | 无 | 无 |

### 内部引用

[BroadPhaseSystem](BroadPhaseSystem.md), [JointStore](JointStore.md), [PhysTransform](PhysTransform.md), [ShapeType](ShapeType.md)

## MarkOverflow

当前 QueryResultsBuf 容量 (初始 256, 溢出后翻倍)

- 签名:

```csharp
public void MarkOverflow(int reasonFlag)
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:182](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `reasonFlag` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `OverflowFlag`.
2. 更新 `OverflowReasonFlags |`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## MarkGatherFailure

- 签名:

```csharp
public void MarkGatherFailure(int reason, int stage, int packedShapeId, int maxShapes)
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:189](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `reason` | int | 调用方传入的业务参数。 |
| `stage` | int | 调用方传入的业务参数。 |
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `maxShapes` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `LastGatherFailureReason`.
2. 更新 `LastGatherFailureStage`.
3. 更新 `LastGatherFailurePackedShapeId`.
4. 更新 `LastGatherFailureEntityIndex`.
5. 更新 `LastGatherFailureShapeSlot`.
6. 更新 `LastGatherFailureUniqueCount`.
7. 更新 `LastGatherFailureMaxShapes`.
8. 执行 `int reasonFlag = reason == CellNarrowGatherFailureReasons.ShapeCapacity`.
9. 执行 `? CellNarrowOverflowReasons.UniqueShapes`.
10. 执行 `: CellNarrowOverflowReasons.InvalidShapeRef;`.
11. 调用 `MarkOverflow(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellNarrowGatherFailureReasons](CellNarrowGatherFailureReasons.md), [CellNarrowOverflowReasons](CellNarrowOverflowReasons.md)

## MarkQueryOverflow

- 签名:

```csharp
public void MarkQueryOverflow(int queryResultCount)
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:206](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `queryResultCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `LastQueryResultCount`.
2. 调用 `MarkOverflow(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellNarrowOverflowReasons](CellNarrowOverflowReasons.md)

## Reset

- 签名:

```csharp
public void Reset()
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:213](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `UniqueCount`.
2. 更新 `DDPairCount`.
3. 更新 `DSPairCount`.
4. 更新 `OverflowFlag`.
5. 更新 `OverflowReasonFlags`.
6. 更新 `LastQueryResultCount`.
7. 更新 `LastGatherFailureReason`.
8. 更新 `LastGatherFailureStage`.
9. 更新 `LastGatherFailurePackedShapeId`.
10. 更新 `LastGatherFailureEntityIndex`.
11. 更新 `LastGatherFailureShapeSlot`.
12. 更新 `LastGatherFailureUniqueCount`.
13. 更新 `LastGatherFailureMaxShapes`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[CellNarrowGatherFailureReasons](CellNarrowGatherFailureReasons.md), [CellNarrowGatherFailureStages](CellNarrowGatherFailureStages.md)
