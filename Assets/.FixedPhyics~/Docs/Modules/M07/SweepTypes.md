# SweepTypes (CCD 数据类型)

> 所属模块: [M07 CCD/TOI](../Module_07_CCD_TOI.md)  
> 目标文件: `Collision/Manifold.cs` (部分), `Collision/Shapes/Shapes.cs` (Sweep)  
> 复用: `FixedBox2DV3` 同名结构体

## 职责

定义 CCD 计算所需的输入/输出/中间数据类型。

---

## 1. Sweep (运动轨迹参数化)

```csharp
/// <summary>
/// Body 在一个时间步内的运动轨迹。
/// 从 (C1, Q1) 到 (C2, Q2) 线性插值。
/// t=0 → 帧起始位置, t=1 → 帧结束位置。
/// LocalCenter: body 局部质心偏移 (用于从 COM 变换到 body origin)。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct Sweep
{
    public FVector2 LocalCenter;  // 16B  body 局部质心
    public FVector2 C1;           // 16B  起始 COM (世界坐标)
    public FVector2 C2;           // 16B  结束 COM (世界坐标)
    public FRot Q1;               // 16B  起始旋转 (cos, sin)
    public FRot Q2;               // 16B  结束旋转
    // Total: 80B
}
```

### GetSweepTransform

```csharp
/// <summary>
/// 在 t ∈ [0,1] 时刻获取 body 的世界变换。
/// Position = Lerp(C1, C2, t) - Rotate(Slerp(Q1, Q2, t), LocalCenter)
/// Rotation = Normalize(Slerp(Q1, Q2, t))
/// </summary>
[BurstCompile]
public static Transform GetSweepTransform(in Sweep sweep, FP t);
```

---

## 2. TOIInput / TOIOutput

```csharp
/// <summary>
/// TOI 计算输入。两个 shape 的 distance proxy + 运动轨迹。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct TOIInput
{
    public DistanceProxy ProxyA;   // shape A 的顶点集 (M02)
    public DistanceProxy ProxyB;   // shape B 的顶点集
    public Sweep SweepA;           // 80B  body A 运动轨迹
    public Sweep SweepB;           // 80B  body B 运动轨迹
    public FP TMax;                // 8B   最大搜索时间 (通常 1.0)
}

/// <summary>
/// TOI 输出状态。
/// </summary>
public enum TOIState : byte
{
    Unknown    = 0,  // 未知 (不应出现)
    Failed     = 1,  // 迭代超限, 未收敛
    Overlapped = 2,  // t=0 时已重叠 (需位置校正)
    Hit        = 3,  // 找到碰撞时刻
    Separated  = 4,  // 整个区间无碰撞
}

/// <summary>
/// TOI 计算输出。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct TOIOutput
{
    public TOIState State;   // 1B
    // padding              // 7B
    public FP T;             // 8B  首次碰撞时刻 (仅 State==Hit 时有效)
    // Total: 16B
}
```

---

## 3. CastOutput (Shape Cast 结果)

```csharp
/// <summary>
/// ShapeCast 结果。用于 query (非 CCD, 但共用结构)。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct CastOutput
{
    public FVector2 Normal;     // 16B  碰撞法线
    public FVector2 Point;      // 16B  碰撞点
    public FP Fraction;         // 8B   碰撞时刻 [0, MaxFraction]
    public int Iterations;      // 4B   GJK 迭代次数
    public bool Hit;            // 1B   是否命中
    // padding                  // 3B
    // Total: 48B
}
```

---

## 4. DistanceProxy (形状代理)

```csharp
/// <summary>
/// 形状的 GJK 代理。将任意 shape 统一为 "顶点集 + 半径"。
/// Circle: 1 vertex (center), radius = circle.Radius
/// Polygon: N vertices, radius = polygon.Radius (skin)
/// </summary>
public struct DistanceProxy
{
    public FVector2* Vertices;  // 顶点指针 (指向 shape 内部数据)
    public int Count;           // 顶点数量
    public FP Radius;           // 形状半径 (膨胀)
}
```

DistanceProxy 在 M02 中定义, CCD 直接复用。
