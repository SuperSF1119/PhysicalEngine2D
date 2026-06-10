# EventTypes (事件结构体)

> 所属模块: [M04 EventSystem](../Module_04_EventSystem.md)  
> 目标文件: `Events/EventTypes.cs`  
> 复用: `FixedBox2DV3/Dynamics/ContactEvents.cs`, `SensorEvents.cs`, `BodyEvents.cs`  
> 特性: 全部 blittable unmanaged struct, `[StructLayout(Sequential)]`

## 职责

定义框架产生的 6 种物理事件结构体。每种事件携带最少必要信息, 由用户通过 ShapeHandle/BodyHandle 反查额外数据。

---

## 1. ContactBeginTouchEvent (接触开始)

```csharp
/// <summary>
/// 两个非 Sensor 形状从非接触变为接触时产生。
/// 仅当至少一方 shape 设置了 EnableContactEvents 标志时产生。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct ContactBeginTouchEvent
{
    public ShapeHandle ShapeA;   // 8B  
    public ShapeHandle ShapeB;   // 8B  
    // Total: 16B
}
```

## 2. ContactEndTouchEvent (接触结束)

```csharp
/// <summary>
/// 两个非 Sensor 形状从接触变为非接触时产生。
/// 也在 shape/body 销毁时为活跃接触补发。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct ContactEndTouchEvent
{
    public ShapeHandle ShapeA;   // 8B  
    public ShapeHandle ShapeB;   // 8B  
    // Total: 16B
}
```

## 3. ContactHitEvent (碰撞冲击)

```csharp
/// <summary>
/// 碰撞冲量超过 HitEventThreshold 时产生。
/// 用于触发音效、粒子、伤害判定等。
/// ApproachSpeed: 所有接触点中最大法向冲量 (近似接近速度)。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct ContactHitEvent
{
    public ShapeHandle ShapeA;   // 8B
    public ShapeHandle ShapeB;   // 8B
    public FVector2 Point;         // 16B  碰撞点 (世界坐标)
    public FVector2 Normal;        // 16B  碰撞法线 (A→B)
    public FP ApproachSpeed;       // 8B   最大法向冲量
    // Total: 56B
}
```

## 4. SensorBeginTouchEvent (Sensor 重叠开始)

```csharp
/// <summary>
/// Sensor 形状与 Visitor 形状首次重叠时产生。
/// SensorShapeId 始终是标记为 IsSensor 的那个。
/// 若两者都是 Sensor, 不产生事件。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct SensorBeginTouchEvent
{
    public ShapeHandle SensorShapeId;  // 8B  Sensor 方
    public ShapeHandle VisitorShapeId; // 8B  非 Sensor 方
    // Total: 16B
}
```

## 5. SensorEndTouchEvent (Sensor 重叠结束)

```csharp
/// <summary>
/// Sensor 形状与 Visitor 形状从重叠变为分离时产生。
/// 也在 shape/body 销毁时为活跃重叠补发。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct SensorEndTouchEvent
{
    public ShapeHandle SensorShapeId;  // 8B
    public ShapeHandle VisitorShapeId; // 8B
    // Total: 16B
}
```

## 6. BodyMoveEvent (Body 移动)

```csharp
/// <summary>
/// 每帧每个 awake body 产生一个 BodyMoveEvent。
/// 用于渲染侧同步 transform (视觉 interpolation 的源数据)。
/// FellAsleep: body 在本步从 awake → sleep (由 M06 SleepSystem 设置)。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct BodyMoveEvent
{
    public FVector2 Position;      // 16B  世界坐标位置
    public FRot Rotation;          // 16B  (cos, sin)
    public BodyHandle BodyId;      // 8B
    public int FellAsleep;         // 4B   bool 用 int 避免 blittable 问题 (0=false, 1=true)
    // padding                     // 4B
    // Total: 48B
}
```

---

## 内存对齐汇总

| 事件类型 | 大小 | 对齐 | 说明 |
|---------|------|------|------|
| ContactBeginTouchEvent | 16B | 8B | 2 × ShapeHandle |
| ContactEndTouchEvent | 16B | 8B | 同上 |
| ContactHitEvent | 56B | 8B | 含碰撞点/法线/速度 |
| SensorBeginTouchEvent | 16B | 8B | Sensor + Visitor |
| SensorEndTouchEvent | 16B | 8B | 同上 |
| BodyMoveEvent | 48B | 8B | Transform + BodyId + Flag |

所有事件 ≤ 1 cache line (64B), 顺序遍历时缓存友好。
