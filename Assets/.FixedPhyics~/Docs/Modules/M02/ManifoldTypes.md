# ManifoldTypes (碰撞流形类型)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `Collision/ManifoldTypes.cs`  
> 复用: `FixedBox2DV3/Collision/Manifold.cs`

## 职责

碰撞检测的输入/输出数据类型。包括碰撞流形 (Manifold)、GJK IO 类型、射线/投射 IO 类型。

## 所属关系

- **Manifold**: ManifoldFunc 输出 → ContactStore (M03 Solver 读取)
- **DistanceCache/DistanceProxy/DistanceInput/Output**: DistanceFunc GJK IO
- **RayCastInput/CastOutput**: GeometryFunc 射线/投射 IO
- **TOIInput/TOIOutput**: DistanceFunc.TimeOfImpact IO (M07 CCD)

---

## Manifold (碰撞流形)

```csharp
/// <summary>
/// 碰撞流形。NarrowPhase 碰撞检测的输出。
/// 包含碰撞法线和 1-2 个接触点。
/// pointCount=0 表示无碰撞。
/// </summary>
public struct Manifold
{
    /// <summary>接触点 1</summary>
    public ManifoldPoint Point1;
    /// <summary>接触点 2</summary>
    public ManifoldPoint Point2;

    /// <summary>碰撞法线 (从 A 指向 B, 世界空间)</summary>
    public FVector2 Normal;

    /// <summary>实际接触点数量 [0, 2]</summary>
    public int PointCount;

    /// <summary>按索引获取接触点 (0=Point1, 1=Point2)。Burst 内联。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly ManifoldPoint GetPoint(int index)
        => index == 0 ? Point1 : Point2;
}

/// <summary>单个接触点</summary>
public struct ManifoldPoint
{
    /// <summary>接触点位置 (世界空间, Shape B 表面上)</summary>
    public FVector2 Point;

    /// <summary>锚点 A (本地空间, Shape A 表面)</summary>
    public FVector2 AnchorA;

    /// <summary>锚点 B (本地空间, Shape B 表面)</summary>
    public FVector2 AnchorB;

    /// <summary>穿透深度 (正=重叠, 负=分离)</summary>
    public FP Separation;

    /// <summary>法向冲量 (warm start, 上一帧的求解结果)</summary>
    public FP NormalImpulse;

    /// <summary>切向冲量 (warm start)</summary>
    public FP TangentImpulse;

    /// <summary>最大法向冲量 (用于 restitution 阈值)</summary>
    public FP MaxNormalImpulse;

    /// <summary>法向速度 (碰撞时的相对速度投影)</summary>
    public FP NormalVelocity;

    /// <summary>接触点 ID (用于跨帧匹配 warm start)</summary>
    public ushort Id;

    /// <summary>该点是否仍持续接触</summary>
    public bool Persisted;
}
```

---

## GJK IO 类型

### DistanceCache

```csharp
/// <summary>
/// GJK 单纯形缓存。跨帧保持, 实现 warm start。
/// 存储在 ContactStore 中每个 Contact 旁。
/// </summary>
public struct DistanceCache  // ~12 bytes
{
    /// <summary>上次单纯形的顶点数</summary>
    public ushort Count;
    /// <summary>Shape A 上的支撑点索引 (3个)</summary>
    public byte IndexA0, IndexA1, IndexA2;
    /// <summary>Shape B 上的支撑点索引 (3个)</summary>
    public byte IndexB0, IndexB1, IndexB2;
}
```

### DistanceProxy

```csharp
/// <summary>
/// 形状的 GJK 支撑函数封装。将任意形状统一为 "顶点集 + 半径"。
/// </summary>
public struct DistanceProxy  // ~140 bytes
{
    /// <summary>顶点集 (最多 8 个)</summary>
    public FixedArray8<FVector2> Vertices;  // 128B
    /// <summary>实际顶点数</summary>
    public int Count;                       // 4B
    /// <summary>形状半径 (GJK Minkowski 膨胀)</summary>
    public FP Radius;                       // 8B
}
```

### DistanceInput / DistanceOutput

```csharp
public struct DistanceInput
{
    public DistanceProxy ProxyA;
    public DistanceProxy ProxyB;
    public Transform TransformA;
    public Transform TransformB;
    public bool UseRadii;
}

public struct DistanceOutput
{
    public FVector2 PointA;     // Shape A 上最近点
    public FVector2 PointB;     // Shape B 上最近点
    public FP Distance;         // 两形状间距离
    public int Iterations;      // GJK 迭代次数
    public int SimplexCount;    // 最终单纯形顶点数
}
```

---

## RayCast / ShapeCast IO 类型

```csharp
public struct RayCastInput
{
    public FVector2 Origin;
    public FVector2 Translation;
    public FP MaxFraction;
}

public struct CastOutput
{
    public FVector2 Normal;
    public FVector2 Point;
    public FP Fraction;
    public int Iterations;
    public bool Hit;
}
```

---

## TOI IO 类型 (M07 使用)

```csharp
public enum TOIState : byte
{
    Unknown, Failed, Overlapped, Hit, Separated
}

public struct TOIInput
{
    public DistanceProxy ProxyA;
    public DistanceProxy ProxyB;
    public Sweep SweepA;
    public Sweep SweepB;
    public FP TMax;
}

public struct TOIOutput
{
    public TOIState State;
    public FP T;
}
```
