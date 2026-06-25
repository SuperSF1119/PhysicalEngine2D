# PreAChunkEntry

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Pre-A 辅助数据: 主线程为每个 companion slot 收集匹配的 (ArchetypeChunk*, Archetype*) 对。 [FatAABBComputeJob](FatAABBComputeJob.md) 以 ChunkEntry 为并行粒度, 一个 Entry = 一个 Chunk。
- 源码位置:
  - [BroadPhase/FatAABBComputeJob.cs:100](../BroadPhase/FatAABBComputeJob.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ChunkBuffer` | byte* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `Arch` | Archetype* | Body Chunk 缓冲区基地址 |
| `HighWaterMark` | int | 所属 Archetype 指针 (访问 FieldOffsets, CompanionLayouts, Capacity 等) |
| `ChunkIndex` | int | 此 Chunk 的 HighWaterMark (SlotAllocator 记录的最大活跃槽位) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FatAABBComputeJob](FatAABBComputeJob.md)
