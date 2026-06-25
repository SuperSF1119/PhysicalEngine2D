# BodyMoveCollectorJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 管线步骤 #14 Body 移动事件并行收集 Job。 遍历 awake body [1..N] → EntityStore 定位 Chunk → [PhysTransform](PhysTransform.md) SoA → [BodyMoveEvent](BodyMoveEvent.md)。 FellAsleep: 检查 SleepMask (M06 [SleepIslandSystem](SleepIslandSystem.md) #12 设置) — 本帧刚入睡则 =1。 Execute(int index): index ∈ [0, awakeBodyCount), simIndex = index + 1 (跳过哨兵)。
- 源码位置:
  - [Systems/BodyMoveCollectionSystem.cs:89](../Systems/BodyMoveCollectionSystem.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `SimToEntity` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `EntityStore` | EntityStore* | SimIndex → EntityIndex 反向映射 ([BodySimSoA](BodySimSoA.md).SimToEntity) |
| `Archetypes` | Archetype* | EntityStore 指针 (定位 Archetype/Chunk/Row) |
| `TransformBitIndex` | int | Archetype 数组指针 ([PhysTransform](PhysTransform.md) SoA 列访问) |
| `WorldIndex` | byte | Archetype 数组指针 ([PhysTransform](PhysTransform.md) SoA 列访问) |
| `Writer` | NativeList<[BodyMoveEvent](BodyMoveEvent.md)>.ParallelWriter | 世界索引 (构造 [BodyHandle](BodyHandle.md) 用) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `index` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[BodyHandle](BodyHandle.md), [BodyMoveEvent](BodyMoveEvent.md), [BodySimSoA](BodySimSoA.md), [PhysTransform](PhysTransform.md), [SleepIslandSystem](SleepIslandSystem.md)

## Execute

BodyMoveEvents 并行写入器 (AddNoResize, 要求预分配容量)

- 签名:

```csharp
public void Execute(int index)
```

- 源码位置: [Systems/BodyMoveCollectionSystem.cs:107](../Systems/BodyMoveCollectionSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int simIdx`.
2. 更新 `int entityIndex`.
3. 如果满足 `entityIndex <= 0`，进入条件分支。
4. 更新 `EntityInfo* info`.
5. 如果满足 `info->ArchetypeIndex < 0`，进入条件分支。
6. 更新 `Archetype* arch`.
7. 更新 `byte* chunkBuf`.
8. 更新 `int row`.
9. 更新 `int xfLocal`.
10. 更新 `int xfField`.
11. 更新 `long* srcPosX`.
12. 更新 `long* srcPosY`.
13. 更新 `long* srcRotC`.
14. 更新 `long* srcRotS`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyHandle](BodyHandle.md), [BodyMoveEvent](BodyMoveEvent.md), [FP](FP.md), [FRot](FRot.md), [FVector2](FVector2.md)
