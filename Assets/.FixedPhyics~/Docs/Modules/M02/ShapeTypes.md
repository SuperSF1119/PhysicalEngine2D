# ShapeTypes (形状类型)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `Collision/Shapes/ShapeTypes.cs`  
> 复用: `FixedBox2DV3/Collision/Shapes/Shapes.cs`, `FixedBox2DV3/Dynamics/UnionShape.cs`

## 职责

定义 5 种碰撞形状的几何数据结构和联合体。

## 所属关系

- **逻辑所属**: Shape 的成员 — 每个 Shape Slot 有一个 ShapeType (存储在 ShapeBP_N.ShapeType) + 独立几何组件 (*Geo_N)
- **ECS 存储**: 按类型独立组件直接挂载在 Body Entity 上 (全 32B 倍数对齐) — CircleGeo_N(32B) / PolygonGeo_N(288B) / CapsuleGeo_N(64B) / SegmentGeo_N(32B) / ChainSegGeo_N(96B), 详见 [ShapeStore.md](../Infrastructure/ShapeStore.md)
- **碰撞计算**: ManifoldFunc 使用完整 UnionShape (~296B, 含法线), 数据来源是 CellNarrowBuffer (Phase B Gather 已补全), 非直接从 ECS 组件
- **使用者**: ManifoldFunc 碰撞函数 (读取两个 Shape 的几何), GeometryFunc AABB/Mass 计算

---

## ShapeType (枚举)

```csharp
/// <summary>形状类型枚举。值用于碰撞分发表索引。</summary>
public enum ShapeType : byte
{
    CircleShape = 0,
    CapsuleShape = 1,
    SegmentShape = 2,
    PolygonShape = 3,
    ChainSegmentShape = 4,
    ShapeTypeCount = 5
}
```

---

## Circle

```csharp
/// <summary>圆形。最简单的碰撞基元。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Circle  // 24 bytes (16B FVector2 + 8B FP)
{
    /// <summary>圆心 (本地空间)</summary>
    public FVector2 Center;
    /// <summary>半径</summary>
    public FP Radius;
}
```

## Capsule

```csharp
/// <summary>胶囊体。两个端点 + 半径定义的扫掠圆。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Capsule  // 40 bytes (16+16+8)
{
    /// <summary>端点 1 (本地空间)</summary>
    public FVector2 Center1;
    /// <summary>端点 2 (本地空间)</summary>
    public FVector2 Center2;
    /// <summary>半径</summary>
    public FP Radius;
}
```

## Segment

```csharp
/// <summary>线段。两个端点定义, 无半径 (零厚度)。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Segment  // 32 bytes (16+16)
{
    public FVector2 Point1;
    public FVector2 Point2;
}
```

## Polygon

```csharp
/// <summary>
/// 凸多边形。最多 8 个顶点。
/// 最大的形状结构, 决定 UnionShape 的存储大小。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct Polygon  // ~296 bytes (128+128+16+8+4+padding)
{
    /// <summary>顶点数组 (逆时针序, 本地空间)</summary>
    public FixedArray8<FVector2> Vertices;   // 8 * 16B = 128B
    /// <summary>边法线数组 (外向, 与 Vertices 对应)</summary>
    public FixedArray8<FVector2> Normals;    // 8 * 16B = 128B
    /// <summary>几何质心</summary>
    public FVector2 Centroid;                // 16B
    /// <summary>圆角半径 (>0 时为圆角多边形)</summary>
    public FP Radius;                        // 8B
    /// <summary>实际顶点数 [3,8]</summary>
    public int Count;                        // 4B
}
```

## ChainSegment

```csharp
/// <summary>
/// 链段。一个 Segment + 两个 Ghost 顶点 (来自链中相邻段)。
/// Ghost 用于法线平滑和消除内部碰撞。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct ChainSegment  // ~52 bytes (16+32+16+4+padding)
{
    /// <summary>前一段的远端点 (Ghost1)</summary>
    public FVector2 Ghost1;
    /// <summary>核心线段</summary>
    public Segment Segment;
    /// <summary>后一段的远端点 (Ghost2)</summary>
    public FVector2 Ghost2;
    /// <summary>所属 Chain 的 ID</summary>
    public int ChainId;
}
```

---

## UnionShape (联合体)

```csharp
/// <summary>
/// 形状几何数据联合体。所有形状类型共享同一内存区域。
/// 实际类型由 ShapeStore.ShapeTypes[i] 决定。
/// 大小由最大成员 Polygon (~296B) 决定。
/// </summary>
[StructLayout(LayoutKind.Explicit)]
public struct UnionShape
{
    [FieldOffset(0)] public Circle Circle;
    [FieldOffset(0)] public Capsule Capsule;
    [FieldOffset(0)] public Segment Segment;
    [FieldOffset(0)] public Polygon Polygon;
    [FieldOffset(0)] public ChainSegment ChainSegment;
}
```

**Size**: ~296 bytes (由 Polygon 决定, 含预计算法线)

### ECS 存储 vs 碰撞计算

#### ECS 存储: per-type 独立组件 (32B 倍数对齐, 含预计算值)

新架构中, 每种形状类型使用独立大小的 ECS 组件, 直接挂载在 Body Entity 上。全部对齐到 32B 倍数, 消除 SoA 数组中 cache line split:

| 形状 | ECS 组件 | 大小 | 预计算值 | 对齐 |
|------|---------|------|---------|------|
| Circle | `CircleGeo_N` | 32B | +RadiusSq (8B) | 32B × 1 |
| Capsule | `CapsuleGeo_N` | 64B | +Direction (16B) + HalfLength (8B) | 32B × 2 |
| Segment | `SegmentGeo_N` | 32B | (已对齐, 无变化) | 32B × 1 |
| Polygon | `PolygonGeo_N` | 288B | +Pad (4B), **含预计算法线** (128B) | 32B × 9 |
| ChainSegment | `ChainSegGeo_N` | 96B | +Direction (16B) + Length (8B) | 32B × 3 |

与旧方案的 144B UnionShape Blob (全类型统一大小) 相比:
- Circle 从 144B → 32B, 节省 112B/shape (78%)
- Capsule 含预计算方向和半长, NarrowPhase 零计算方向向量
- **Polygon 含法线**: 法线直接存储在 PolygonGeo_N 中 (128B), Phase B Gather 时零计算

**ShapeType 存储位置**: 形状类型枚举存储在 `ShapeBP_N.ShapeType` 字段中 (Hot 组件), Phase B Gather (PairFindingJob.EnsureGathered) 使用它确定读取哪种几何组件。

#### 碰撞计算: UnionShape (不变)

碰撞函数 (ManifoldFunc) 仍使用完整的 `UnionShape` (~296B, 含法线), 但数据来源是 `CellNarrowBuffer` (Phase B Gather 已从 ECS 组件收集), 非直接从 ECS Chunk 读取。

### ECS 组件 ↔ CellNarrowBuffer 数据流

```
ECS Body Chunk:
  PolygonGeo_0 (288B, 含法线)  ─┐
  CircleGeo_0 (32B)             ─┤  Phase B Gather (PairFindingJob.EnsureGathered)
  ShapeMat_0 (32B)              ─┤  (根据 ShapeBP_0.ShapeType 分发)
  PhysTransform (32B)           ─┘
         │
         ▼
  CellNarrowBuffer.GeometryBlobs (按 MaxGeoSize 对齐)
         │
         ▼
  NarrowPhase: ManifoldFunc(UnionShape, UnionShape)
```

### 10K shapes 几何内存估算 (6K Circle / 3K Polygon / 1K Capsule)

| 方案 | 计算 | 几何总量 |
|------|------|---------|
| 旧方案 (144B UnionShape Blob) | 10K × 144B | **1.44 MB** |
| 旧方案 (296B UnionShape 全量) | 10K × 296B | **2.96 MB** |
| **新方案 (per-type, 32B 对齐)** | 6K×32B + 3K×288B + 1K×64B | **1.12 MB** |

新方案几何内存比旧 Blob 方案节省 ~22%, 同时含预计算值 (RadiusSq, Direction, Normals) 且零 cache line split。
