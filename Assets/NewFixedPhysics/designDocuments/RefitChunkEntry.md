# RefitChunkEntry

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Phase R1 辅助: 主线程为每个 Companion Slot 收集匹配的 Chunk 信息。 包含 GlobalChunkIndex 用于 ChunkRefitDirtyFlags 查找。
- 源码位置:
  - [BroadPhase/BVHRefitJobs.cs:536](../BroadPhase/BVHRefitJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ChunkBuffer` | byte* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `Arch` | Archetype* | Body Chunk 缓冲区基地址 |
| `HighWaterMark` | int | 所属 Archetype 指针 |
| `GlobalChunkIndex` | int | 此 Chunk 的 HighWaterMark |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
