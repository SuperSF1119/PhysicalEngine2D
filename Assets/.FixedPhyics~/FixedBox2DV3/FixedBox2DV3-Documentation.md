# FixedBox2DV3 代码说明文档

> **定点数版 Box2D v3 物理引擎** — 基于 Box2D v3 架构移植，使用 Q31.32 定点数（`FP`/`Fix64`）实现确定性物理模拟，  
> 集成 Unity Burst Jobs 并行计算和 4-wide SIMD 加速。适用于帧同步 / 回滚网络架构的物理场景。

---

## 目录

1. [架构概览](#1-架构概览)
2. [目录结构](#2-目录结构)
3. [Common 模块 — 基础类型](#3-common-模块--基础类型)
4. [Collision 模块 — 碰撞检测](#4-collision-模块--碰撞检测)
5. [Dynamics 模块 — 物理模拟](#5-dynamics-模块--物理模拟)
6. [Tests 模块 — 测试与基准](#6-tests-模块--测试与基准)
7. [核心 API 参考](#7-核心-api-参考)
8. [模块依赖关系](#8-模块依赖关系)
9. [使用示例](#9-使用示例)
10. [Mermaid 图表](#10-mermaid-图表)

---

## 1. 架构概览

```
┌──────────────────────────────────────────────────┐
│                    Tests                          │
│  PhysicsStressTest / WorldIntegrationTest / ...   │
├──────────────────────────────────────────────────┤
│                  Dynamics                         │
│  World · Body · Contact · Solver · BroadPhase     │
│  ConstraintGraph · Island · Joint · Shape         │
├──────────────────────────────────────────────────┤
│                  Collision                         │
│  ManifoldFunc · DistanceFunc · AABB · Shapes      │
│  DynamicTree · GJK · TOI                          │
├──────────────────────────────────────────────────┤
│                   Common                          │
│  FP · FVector2 · Rot · Transform · B2Math         │
│  B2Array · IdPool · B2HashSet · BitSet            │
│  FPW4 · FVec2W4 · FRotW4 (SIMD)                  │
└──────────────────────────────────────────────────┘
```

**核心特性：**

| 特性 | 说明 |
|------|------|
| 定点数运算 | 全部物理计算使用 `FP`（Q31.32 Fix64），保证跨平台 bit-identical |
| Box2D v3 架构 | 基于 Erin Catto Box2D v3 的 ECS 化设计，非 v2 的面向对象架构 |
| Burst Jobs | `IntegrateVelocitiesJob`、`IntegratePositionsJob`、`FinalizeBodiesJob` 等并行 Job |
| 4-Wide SIMD | `FPW4`、`FVec2W4`、`FRotW4` 用于约束求解器的批量计算 |
| 图着色并行求解 | `ConstraintGraph` 使用 12 色图着色，实现接触约束的无数据竞争并行求解 |

---

## 2. 目录结构

```
FixedBox2DV3/
├── Common/                         # 基础类型、数学库、容器
│   ├── Math/                       # FP, FVector2, FVector3, FMath, LUT 表, 矩阵
│   │   ├── FP.cs                   # Q31.32 定点数核心类型
│   │   ├── FVector2.cs             # 二维定点向量
│   │   ├── FVector3.cs             # 三维定点向量
│   │   ├── FMath.cs                # 数学常量与辅助函数
│   │   ├── Fix64SinLut.cs          # Sin 查找表
│   │   ├── Fix64TanLut.cs          # Tan 查找表
│   │   ├── AcosLut.cs              # Acos 查找表
│   │   ├── Matrix2x2.cs            # 2×2 矩阵
│   │   ├── Matrix3x3.cs            # 3×3 矩阵
│   │   ├── FRandom.cs              # 梅森旋转 RNG (确定性随机)
│   │   └── EnumExtensions.cs       # 枚举标志位辅助
│   ├── Simd/                       # 4-wide SIMD 定点类型
│   │   ├── FPW4.cs                 # 4-wide FP 运算
│   │   ├── FVec2W4.cs              # 4-wide FVector2 运算
│   │   └── FRotW4.cs               # 4-wide Rot 运算
│   ├── FixedArray/                 # 栈上固定数组
│   │   ├── IFixedArray.cs          # 接口定义
│   │   ├── FixedArray3.cs          # 3 元素
│   │   └── FixedArray8.cs          # 8 元素
│   ├── Pool/                       # 对象/数组池
│   │   ├── B2ObjectPool.cs         # 线程安全对象池
│   │   └── B2ArrayPool.cs          # ArrayPool<T> 包装
│   ├── B2Array.cs                  # 动态数组 (池化存储)
│   ├── B2HashSet.cs                # 哈希集合 (碰撞对去重)
│   ├── B2Math.cs                   # 向量/变换运算函数库
│   ├── BitSet.cs                   # 位集合 (图着色)
│   ├── BitTool.cs                  # CTZ/CLZ/RoundUpPow2
│   ├── BodyId.cs                   # Body 句柄 (Index1 + Revision)
│   ├── ShapeId.cs                  # Shape 句柄
│   ├── JointId.cs                  # Joint 句柄
│   ├── WorldId.cs                  # World 句柄
│   ├── ChainId.cs                  # Chain 句柄
│   ├── Core.cs                     # 全局常量
│   ├── Guard.cs                    # 数组边界检查
│   ├── HashTool.cs                 # 哈希辅助
│   ├── IdPool.cs                   # ID 分配/回收池
│   ├── InterlockedHelper.cs        # 原子操作辅助
│   ├── ArrayHelper.cs              # 数组填充/归还
│   ├── QueryTypes.cs               # 查询回调委托/过滤器
│   ├── Rot.cs                      # 旋转 (cos, sin)
│   ├── Softness.cs                 # 弹性约束参数
│   ├── Transform.cs                # 变换 (位置 + 旋转)
│   ├── WorkerStack.cs              # 线程安全栈
│   └── Box2DSharpBridge.cs         # Box2DSharp 互操作桩类型
│
├── Collision/                      # 碰撞检测
│   ├── AABB.cs                     # 轴对齐包围盒
│   ├── Manifold.cs                 # 接触流形、距离缓存
│   ├── ManifoldFunc.cs             # 碰撞函数 (圆×圆, 多边形×多边形 等)
│   ├── DistanceFunc.cs             # GJK 距离算法
│   ├── Geometry/                   # 几何算法 (来自 Box2DSharp)
│   │   ├── Geometry.cs             # ShapeType, Filter, AABB 计算
│   │   ├── DistanceAlgorithm.cs    # GJK 距离
│   │   ├── DynamicTree.cs          # AABB 动态树 (宽相)
│   │   ├── BroadPhase.cs           # Box2DSharp 宽相
│   │   ├── Simplex.cs              # GJK 单纯形
│   │   ├── SimplexVertex.cs        # 单纯形顶点
│   │   ├── SimplexCache.cs         # 单纯形缓存
│   │   ├── ShapeCastInput.cs       # 形状投射输入
│   │   └── ShapeCastOutput.cs      # 形状投射输出
│   ├── Distance/                   # 连续碰撞检测
│   │   └── TimeOfImpact.cs         # TOI 计算
│   └── Shapes/                     # 形状定义
│       └── Shapes.cs               # Circle, Capsule, Segment, Polygon, ChainSegment, MassData
│
├── Dynamics/                       # 物理模拟核心
│   ├── World.cs                    # 世界管理 (创建/销毁/步进/事件)
│   ├── Body.cs                     # 刚体元数据
│   ├── BodySim.cs                  # 刚体求解器数据
│   ├── BodyState.cs                # 刚体运动状态
│   ├── BodyStateSoA.cs             # SoA 布局 (NativeArray 友好)
│   ├── BodyDef.cs                  # 刚体创建定义
│   ├── BodyEvents.cs               # 刚体移动事件
│   ├── Shape.cs                    # 形状管理 (AABB/质量/代理)
│   ├── ShapeDef.cs                 # 形状创建定义
│   ├── UnionShape.cs               # 形状联合体 (Circle|Capsule|Polygon|...)
│   ├── ChainDef.cs                 # 链形状定义
│   ├── Contact.cs                  # 接触管理
│   ├── ContactSim.cs               # 接触求解数据
│   ├── ContactTypes.cs             # 接触标志/图颜色/数组类型
│   ├── ContactEvents.cs            # 接触事件
│   ├── ContactSolver.cs            # 接触约束求解器 (含 FPW4 SIMD)
│   ├── Solver.cs                   # 求解器 (Burst Jobs 集成)
│   ├── SolverSet.cs                # 求解器集 (Awake/Static/Sleeping)
│   ├── SolverTypes.cs              # 求解器类型/阶段/块
│   ├── ConstraintGraph.cs          # 图着色约束图
│   ├── Island.cs                   # 岛屿 (连通子图)
│   ├── BroadPhase.cs               # 宽相碰撞检测 (FixedBox2DV3)
│   ├── SensorEvents.cs             # 传感器事件
│   ├── Joint.cs                    # 关节元数据
│   ├── JointSim.cs                 # 关节求解数据
│   ├── JointTypes.cs               # 关节类型/定义
│   ├── JointSolverContext.cs       # 关节求解上下文
│   └── Joints/                     # 关节实现
│       ├── DistanceJointFunc.cs    # 距离关节
│       ├── RevoluteJointFunc.cs    # 旋转关节
│       ├── PrismaticJointFunc.cs   # 平移关节
│       ├── WeldJointFunc.cs        # 焊接关节
│       └── OtherJointFunc.cs       # 轮/电机/鼠标关节
│
└── Tests/                          # 测试与基准
    ├── FixedPhysicsTestRunner.cs   # 测试运行器 (MonoBehaviour)
    ├── WorldIntegrationTest.cs     # 世界集成测试
    ├── PhysicsStressTest.cs        # ECS 压力测试 (1000+ 刚体)
    ├── SolverBenchmark.cs          # 求解器性能基准
    ├── FPW4DeterminismTest.cs      # SIMD 确定性验证
    └── MigrationTests.cs           # 迁移/回归测试
```

---

## 3. Common 模块 — 基础类型

### 3.1 FP（定点数）

`FP` 是整个物理引擎的核心数值类型，使用 **Q31.32** 格式（32 位整数部分 + 32 位小数部分）。

```csharp
public struct FP : IEquatable<FP>, IComparable<FP>
{
    long m_rawValue;  // 原始 64 位整数值

    // 常量
    public static readonly FP Zero, One, MinusOne, Pi, PiOver2, E;

    // 运算符: +, -, *, /, %, ==, !=, <, >, <=, >=
    // 数学函数: Sqrt, Sin, Cos, Tan, Acos, Atan2, Abs, Min, Max, Floor, Ceiling, Round

    // 类型转换
    public static implicit operator FP(int value);
    public static implicit operator FP(float value);
    public static implicit operator FP(decimal value);
    public static explicit operator float(FP value);
    public static explicit operator int(FP value);
    public static explicit operator decimal(FP value);
}
```

**确定性保证：** 所有运算使用纯整数逻辑，Sin/Cos/Tan 使用预计算 LUT（查找表），避免浮点数的跨平台差异。

### 3.2 FVector2 / FVector3

```csharp
public struct FVector2
{
    public FP X, Y;
    public static readonly FVector2 Zero, One, UnitX, UnitY;
    public FP Length();
    public FP LengthSquared();
    public static FP Dot(FVector2 a, FVector2 b);
    public static FP Cross(FVector2 a, FVector2 b);
}
```

### 3.3 Transform / Rot

```csharp
public struct Transform   // 刚体变换
{
    public FVector2 P;    // 位置
    public Rot Q;         // 旋转
}

public struct Rot         // 旋转（余弦 + 正弦）
{
    public FP C;          // cos(angle)
    public FP S;          // sin(angle)
    public static readonly Rot Identity;
    public FP GetAngle();
}
```

### 3.4 B2Math（数学运算库）

```csharp
public static class B2Math
{
    // 向量运算
    public static FP Dot(FVector2 a, FVector2 b);
    public static FP Cross(FVector2 a, FVector2 b);
    public static FVector2 MulSV(FP s, FVector2 v);           // 标量 × 向量
    public static FVector2 MulAdd(FVector2 a, FP s, FVector2 b); // a + s * b
    public static FVector2 Lerp(FVector2 a, FVector2 b, FP t);

    // 变换运算
    public static FVector2 TransformPoint(Transform xf, FVector2 p);
    public static FVector2 InvTransformPoint(Transform xf, FVector2 p);
    public static FVector2 RotateVector(Rot q, FVector2 v);
    public static FVector2 InvRotateVector(Rot q, FVector2 v);
    public static Rot MulRot(Rot q, Rot r);
    public static Rot NormalizeRot(Rot q);
    public static Rot IntegrateRotation(Rot q, FP deltaAngle);
}
```

### 3.5 句柄系统（ID + Revision）

所有实体使用 **句柄模式**（索引 + 版本号），避免悬空引用：

```csharp
public struct BodyId   { public ushort Index1; public ushort World0; public ushort Revision; }
public struct ShapeId  { public int Index1; public ushort World0; public ushort Revision; }
public struct JointId  { public int Index1; public ushort World0; public ushort Revision; }
public struct WorldId  { public ushort Index1; public ushort Revision; }
```

`IdPool` 管理 ID 的分配与回收，释放后的 ID 会被复用，但 Revision 递增以检测失效引用。

### 3.6 容器

| 类型 | 说明 |
|------|------|
| `B2Array<T>` | 动态数组，使用 `B2ArrayPool` 池化底层 `T[]`，避免频繁 GC |
| `B2HashSet` | 开放寻址哈希集合，用于碰撞对去重 |
| `BitSet` | 位集合，用于图着色标记 |
| `IdPool` | ID 分配/回收池，支持 Revision |
| `B2ObjectPool<T>` | 线程安全对象池 |
| `B2ArrayPool<T>` | `ArrayPool<T>.Shared` 的薄包装 |

### 3.7 SIMD 类型（4-Wide）

用于接触约束求解器的批量计算：

```csharp
public struct FPW4     // 4 个 FP 并行运算
public struct FVec2W4  // 4 个 FVector2 并行运算 (X: FPW4, Y: FPW4)
public struct FRotW4   // 4 个 Rot 并行运算 (C: FPW4, S: FPW4)
```

---

## 4. Collision 模块 — 碰撞检测

### 4.1 形状类型

```csharp
public enum ShapeType
{
    CircleShape,       // 圆形
    CapsuleShape,      // 胶囊
    SegmentShape,      // 线段
    PolygonShape,      // 凸多边形 (最多 8 顶点)
    ChainSegmentShape  // 链线段
}

public struct Circle   { public FVector2 Center; public FP Radius; }
public struct Capsule  { public FVector2 Center1, Center2; public FP Radius; }
public struct Segment  { public FVector2 Point1, Point2; }
public struct Polygon  { public FixedArray8<FVector2> Vertices, Normals; public int Count; public FP Radius; public FVector2 Centroid; }
```

### 4.2 AABB

```csharp
public struct AABB
{
    public FVector2 LowerBound;
    public FVector2 UpperBound;
    public static bool Overlaps(AABB a, AABB b);
    public FP Perimeter();
    public bool RayCast(FVector2 p1, FVector2 p2);
}
```

### 4.3 碰撞检测函数

`ManifoldFunc` 提供所有形状对的碰撞检测：

```csharp
public static class ManifoldFunc
{
    public static Manifold CollideCircles(Circle circleA, Transform xfA, Circle circleB, Transform xfB);
    public static Manifold CollideCapsuleAndCircle(Capsule capsuleA, Transform xfA, Circle circleB, Transform xfB);
    public static Manifold CollidePolygonAndCircle(Polygon polygonA, Transform xfA, Circle circleB, Transform xfB);
    public static Manifold CollidePolygons(Polygon polyA, Transform xfA, Polygon polyB, Transform xfB);
    // ... 更多碰撞对组合
}
```

### 4.4 距离算法（GJK）

```csharp
public static class DistanceFunc
{
    // GJK 距离查询
    public static DistanceOutput ShapeDistance(ref DistanceCache cache, DistanceInput input, ...);

    // 创建距离代理
    public static DistanceProxy MakeProxy(FVector2 center, FP radius);
    public static DistanceProxy MakeProxy(Span<FVector2> vertices, int count, FP radius);
}
```

### 4.5 宽相碰撞（DynamicTree）

使用 Box2DSharp 的 `DynamicTree`（AABB 树）进行宽相碰撞检测：

- 每种 `BodyType`（Static/Dynamic/Kinematic）各一棵树
- `BroadPhase.UpdateBroadPhasePairs()` 查询重叠对并创建 Contact

---

## 5. Dynamics 模块 — 物理模拟

### 5.1 World（世界）

世界是物理模拟的顶层容器，管理所有实体和每帧步进。

```csharp
public class World
{
    // 核心数据
    public BroadPhase BroadPhase;
    public ConstraintGraph ConstraintGraph;
    public B2Array<Body> BodyArray;
    public B2Array<Shape> ShapeArray;
    public B2Array<Contact> ContactArray;
    public B2Array<Joint> JointArray;
    public B2Array<Island> IslandArray;
    public B2Array<SolverSet> SolverSetArray;

    // 事件缓冲
    public B2Array<BodyMoveEvent> BodyMoveEventArray;
    public B2Array<ContactBeginTouchEvent> ContactBeginArray;
    // ...

    // 全局参数
    public FVector2 Gravity;
    public FP ContactHertz, ContactDampingRatio;
    public FP JointHertz, JointDampingRatio;
    public bool EnableSleep, EnableContinuous;
}
```

### 5.2 Body（刚体）

Box2D v3 将刚体数据分为三部分：

| 类型 | 用途 | 存储位置 |
|------|------|---------|
| `Body` (class) | 元数据：SetIndex, ShapeId 链表, ContactKey 链表 | `World.BodyArray` |
| `BodySim` (struct) | 求解器数据：Transform, Center, Mass, Inertia, Force, Torque | `SolverSet.Sims` |
| `BodyState` (struct) | 运动状态：LinearVelocity, AngularVelocity, DeltaPosition | `SolverSet.States` |

刚体类型：

```csharp
public enum BodyType
{
    StaticBody,     // 静态（质量无限大，不移动）
    KinematicBody,  // 运动学（用户控制速度，不受力）
    DynamicBody,    // 动态（受力和碰撞影响）
}
```

### 5.3 Shape（形状）

```csharp
public class Shape
{
    public int Id, BodyId;
    public ShapeType Type;
    public FP Density, Friction, Restitution;
    public AABB AABB, FatAABB;
    public Filter Filter;
    public UnionShape Union;   // 存储具体形状数据
    public bool IsSensor;

    // 关键方法
    public AABB ComputeShapeAABB(Transform xf);
    public MassData ComputeShapeMass();
    public ShapeExtent ComputeShapeExtent(FVector2 localCenter);
}
```

### 5.4 Contact（接触）

```csharp
public class Contact
{
    public int SetIndex, ColorIndex;
    public int ShapeIdA, ShapeIdB;
    public ContactFlags Flags;

    // 创建/销毁
    public static void CreateContact(World world, Shape shapeA, int bodyIdA, Shape shapeB, int bodyIdB);
    public static void DestroyContact(World world, int contactId, bool wakeBodies);

    // 更新碰撞检测
    public static void UpdateContact(World world, ContactSim contactSim,
        Shape shapeA, Transform xfA, FVector2 centerOffsetA,
        Shape shapeB, Transform xfB, FVector2 centerOffsetB);
}
```

### 5.5 Solver（求解器）

求解器使用 Burst Jobs 进行并行计算：

```
每帧步进流程 (World.Step):
┌─────────────────────────────────────────────┐
│  1. SyncShapeAABBs     — 同步形状 AABB       │
│  2. UpdateBroadPhasePairs — 宽相碰撞对检测    │
│  3. Collide            — 窄相碰撞检测         │
│  4. ProcessContactStateChanges — 接触事件处理  │
│  5. PrepareStepContext  — 准备求解上下文       │
│  6. Solver.Solve        — 约束求解 (子步循环)  │
│     ├─ IntegrateVelocitiesJob (Burst)         │
│     ├─ [ContactSolver] (TODO: SIMD 约束)      │
│     └─ IntegratePositionsJob (Burst)          │
│  7. FinalizeBodiesJob   — 应用位移/旋转 (Burst)│
│  8. PopulateBodyMoveEvents — 填充移动事件      │
└─────────────────────────────────────────────┘
```

**Burst Jobs：**

| Job | 功能 |
|-----|------|
| `IntegrateVelocitiesJob` | 重力积分 + 阻尼 + 速度限制 |
| `IntegratePositionsJob` | 速度 → 位移/旋转增量 |
| `FinalizeBodiesJob` | 应用增量到 Transform，清零力/扭矩 |

### 5.6 SolverSet（求解器集）

Box2D v3 按睡眠状态分组管理刚体：

| 集合 | 索引 | 说明 |
|------|------|------|
| StaticSet | 0 | 静态刚体 |
| DisabledSet | 1 | 禁用的刚体 |
| AwakeSet | 2 | 活跃刚体（每帧求解） |
| SleepingSet | 3+ | 睡眠岛屿（跳过求解） |

```csharp
public class SolverSet
{
    public B2Array<BodySim> Sims;
    public B2Array<BodyState> States;
    public B2Array<JointSim> Joints;
    public ContactArray Contacts;
    public B2Array<IslandSim> Islands;
}
```

### 5.7 ConstraintGraph（约束图）

使用 **图着色** 将接触约束分配到不同颜色组，同一颜色的约束互不相关，可并行求解：

```csharp
public class ConstraintGraph
{
    public GraphColor[] Colors;  // 12 色 + 1 溢出
}

public class GraphColor
{
    public BitSet BodySet;
    public ContactArray Contacts;
    public JointArray Joints;
    public ContactConstraintFPW4[] ContactConstraints;  // 4-wide SIMD 约束
}
```

### 5.8 BroadPhase（宽相碰撞）

```csharp
public class BroadPhase
{
    public B2DTree[] Trees;    // 每种 BodyType 一棵 AABB 树
    public B2HashSet MoveSet;  // 已移动的代理集合
    public B2Array<int> MoveArray;
    public B2HashSet PairSet;

    // 核心流程
    public int CreateProxy(BodyType type, AABB aabb, ulong categoryBits, int shapeIndex, bool forcePair);
    public void MoveProxy(int proxyKey, AABB aabb);
    public static void UpdateBroadPhasePairs(World world);  // 查找新碰撞对
}
```

### 5.9 Joint（关节）

支持的关节类型：

| 类型 | 说明 |
|------|------|
| `DistanceJoint` | 距离关节 — 维持两点距离 |
| `RevoluteJoint` | 旋转关节 — 绕锚点旋转 |
| `PrismaticJoint` | 平移关节 — 沿轴滑动 |
| `WeldJoint` | 焊接关节 — 刚性连接 |
| `WheelJoint` | 轮关节 — 弹簧+旋转 |
| `MotorJoint` | 电机关节 — 位移/角度目标 |
| `MouseJoint` | 鼠标关节 — 拖拽 |

每种关节都有对应的 `Prepare` 和 `Solve` 函数。

### 5.10 事件系统

```csharp
// 刚体移动事件
public struct BodyMoveEvent { public Transform Transform; public BodyId BodyId; public bool FellAsleep; }

// 接触事件
public struct ContactBeginTouchEvent { public ShapeId ShapeIdA, ShapeIdB; }
public struct ContactEndTouchEvent   { public ShapeId ShapeIdA, ShapeIdB; }
public struct ContactHitEvent        { public ShapeId ShapeIdA, ShapeIdB; public FVector2 Point, Normal; public FP ApproachSpeed; }

// 传感器事件
public struct SensorBeginTouchEvent  { public ShapeId SensorShapeId, VisitorShapeId; }
public struct SensorEndTouchEvent    { public ShapeId SensorShapeId, VisitorShapeId; }

// 获取事件
BodyEvents events = World.GetBodyEvents(worldId);
SensorEvents sensors = World.GetSensorEvents(worldId);
ContactEvents contacts = World.GetContactEvents(worldId);
```

---

## 6. Tests 模块 — 测试与基准

| 文件 | 功能 |
|------|------|
| `FixedPhysicsTestRunner.cs` | MonoBehaviour 测试运行器，Inspector 中开启 RunOnStart |
| `WorldIntegrationTest.cs` | 世界创建/销毁、刚体步进、移动事件、确定性验证 |
| `PhysicsStressTest.cs` | ECS 风格压力测试：1000+ 刚体、NativeArray 存储、GL 渲染 |
| `SolverBenchmark.cs` | FPW4 vs 标量性能对比：加法/乘法/点积/世界步进 |
| `FPW4DeterminismTest.cs` | SIMD (FPW4) 与标量 bit-identical 确定性验证 |
| `MigrationTests.cs` | 扩展运算、FP 模糊测试、FRotW4、IdPool、SIMD 一致性 |

---

## 7. 核心 API 参考

### 7.1 世界管理

```csharp
// 创建世界
WorldDef def = WorldDef.DefaultWorldDef();
def.Gravity = new FVector2(FP.Zero, (FP)(-10));
WorldId worldId = World.CreateWorld(def);

// 步进
World.Step(worldId, (FP)0.016m, subStepCount: 4);

// 销毁
World.DestroyWorld(worldId);
```

### 7.2 刚体创建

```csharp
// 动态刚体
var bodyDef = BodyDef.DefaultBodyDef();
bodyDef.Type = BodyType.DynamicBody;
bodyDef.Position = new FVector2((FP)0, (FP)10);
bodyDef.LinearVelocity = new FVector2((FP)5, FP.Zero);
BodyId bodyId = World.CreateBody(worldId, bodyDef);

// 静态刚体
bodyDef.Type = BodyType.StaticBody;
bodyDef.Position = new FVector2(FP.Zero, FP.Zero);
BodyId groundId = World.CreateBody(worldId, bodyDef);
```

### 7.3 形状创建

```csharp
var shapeDef = ShapeDef.DefaultShapeDef();
shapeDef.Density = (FP)1;
shapeDef.Friction = (FP)0.3m;
shapeDef.Restitution = (FP)0.5m;

// 圆形
var circle = new Circle(FVector2.Zero, (FP)0.5m);
ShapeId shapeId = World.CreateCircleShape(worldId, bodyId, shapeDef, circle);

// 方形
var box = Geometry.MakeBox((FP)1, (FP)1);
ShapeId boxId = World.CreatePolygonShape(worldId, bodyId, shapeDef, box);
```

### 7.4 读取事件

```csharp
// 步进后获取移动事件
World.Step(worldId, dt, subSteps);
BodyEvents events = World.GetBodyEvents(worldId);

for (int i = 0; i < events.MoveCount; i++)
{
    var ev = events.MoveEvents.Span[i];
    // ev.Transform.P — 位置
    // ev.Transform.Q — 旋转
    // ev.BodyId      — 刚体 ID
    // ev.FellAsleep   — 是否进入睡眠
}
```

### 7.5 查询

```csharp
// 获取刚体位置/速度
var transform = World.GetBodyTransform(worldId, bodyId);
var velocity = World.GetBodyLinearVelocity(worldId, bodyId);

// 施加力/冲量
World.ApplyForce(worldId, bodyId, force, point);
World.ApplyLinearImpulse(worldId, bodyId, impulse);
```

---

## 8. 模块依赖关系

```
Common (FP, FVector2, Rot, Transform, B2Math, ID, 容器, SIMD)
   │
   ├── Collision (Manifold, Distance, AABB, Shapes)
   │      │
   │      ├── Collision/Geometry (DynamicTree, GJK, Box2DSharp 桥接)
   │      │
   │      └── Collision/Distance (TOI)
   │
   └── Dynamics
          ├── Body, Shape, Contact (实体管理)
          ├── BroadPhase (宽相，使用 Box2DSharp DynamicTree)
          ├── Solver (Burst Jobs 求解)
          ├── ContactSolver (SIMD 约束求解，使用 FPW4/FVec2W4)
          ├── ConstraintGraph (图着色)
          ├── Island (岛屿/睡眠)
          └── Joint (关节)

外部依赖:
├── Unity.Burst (BurstCompile, IJobParallelFor)
├── Unity.Collections (NativeArray, Allocator)
├── Unity.Jobs (JobHandle)
└── Box2DSharp (DynamicTree, Vec2, AABB — 浮点宽相树)
```

---

## 9. 使用示例

### 最小示例：创建世界 + 动态刚体 + 步进

```csharp
using Box2DSharp.Common;
using FixedBox2DV3;

// 1. 创建世界
var worldDef = WorldDef.DefaultWorldDef();
worldDef.Gravity = new FVector2(FP.Zero, (FP)(-10));
WorldId worldId = World.CreateWorld(worldDef);

// 2. 创建地面
var groundDef = BodyDef.DefaultBodyDef();
groundDef.Type = BodyType.StaticBody;
var groundId = World.CreateBody(worldId, groundDef);
var groundShape = ShapeDef.DefaultShapeDef();
var groundBox = Geometry.MakeBox((FP)50, (FP)1);
World.CreatePolygonShape(worldId, groundId, groundShape, groundBox);

// 3. 创建动态球体
var ballDef = BodyDef.DefaultBodyDef();
ballDef.Type = BodyType.DynamicBody;
ballDef.Position = new FVector2(FP.Zero, (FP)10);
var ballId = World.CreateBody(worldId, ballDef);
var ballShape = ShapeDef.DefaultShapeDef();
ballShape.Density = FP.One;
ballShape.Restitution = (FP)0.7m;
World.CreateCircleShape(worldId, ballId, ballShape, new Circle(FVector2.Zero, FP.One));

// 4. 模拟循环
for (int i = 0; i < 300; i++)
{
    World.Step(worldId, (FP)0.016m, 4);

    var events = World.GetBodyEvents(worldId);
    for (int j = 0; j < events.MoveCount; j++)
    {
        var e = events.MoveEvents.Span[j];
        // 使用 e.Transform 更新渲染位置
    }
}

// 5. 清理
World.DestroyWorld(worldId);
```

---

## 10. Mermaid 图表

### 10.1 模块层级架构图

```mermaid
graph TB
    subgraph Tests["Tests 测试层"]
        PST[PhysicsStressTest]
        WIT[WorldIntegrationTest]
        SB[SolverBenchmark]
        FDT[FPW4DeterminismTest]
    end

    subgraph Dynamics["Dynamics 动力学层"]
        World[World<br/>世界管理]
        Body[Body / BodySim / BodyState<br/>刚体三层数据]
        Shape[Shape / ShapeDef<br/>形状管理]
        Contact[Contact / ContactSim<br/>接触管理]
        Solver[Solver<br/>Burst Jobs 求解]
        CS[ContactSolver<br/>SIMD 约束求解]
        BP[BroadPhase<br/>宽相碰撞]
        CG[ConstraintGraph<br/>图着色]
        Island[Island<br/>岛屿/睡眠]
        Joint[Joint / JointFunc<br/>关节系统]
        Events[BodyEvents / ContactEvents<br/>事件缓冲]
    end

    subgraph Collision["Collision 碰撞层"]
        MF[ManifoldFunc<br/>碰撞检测函数]
        DF[DistanceFunc<br/>GJK 距离算法]
        AABB_T[AABB<br/>包围盒]
        Shapes[Circle / Capsule / Polygon<br/>形状几何]
        DT[DynamicTree<br/>AABB 树]
        TOI[TimeOfImpact<br/>连续碰撞]
    end

    subgraph Common["Common 基础层"]
        FP_T[FP<br/>Q31.32 定点数]
        FV2[FVector2 / FVector3<br/>定点向量]
        B2M[B2Math<br/>数学运算]
        TF[Transform / Rot<br/>变换/旋转]
        IDs[BodyId / ShapeId / WorldId<br/>句柄系统]
        Containers[B2Array / B2HashSet / BitSet<br/>容器]
        SIMD[FPW4 / FVec2W4 / FRotW4<br/>4-Wide SIMD]
        Pool[IdPool / B2ObjectPool<br/>对象池]
    end

    Tests --> Dynamics
    Dynamics --> Collision
    Collision --> Common
    CS --> SIMD

    World --> BP
    World --> Solver
    World --> Contact
    World --> Events
    BP --> DT
    Contact --> MF
    Solver --> Body
    CG --> Contact
```

### 10.2 核心类关系图

```mermaid
classDiagram
    class World {
        +BroadPhase BroadPhase
        +ConstraintGraph ConstraintGraph
        +B2Array~Body~ BodyArray
        +B2Array~Shape~ ShapeArray
        +B2Array~Contact~ ContactArray
        +B2Array~SolverSet~ SolverSetArray
        +B2Array~BodyMoveEvent~ BodyMoveEventArray
        +FVector2 Gravity
        +bool EnableSleep
        +CreateWorld(WorldDef) WorldId
        +DestroyWorld(WorldId)
        +Step(WorldId, FP, int)
        +CreateBody(WorldId, BodyDef) BodyId
        +CreateCircleShape(WorldId, BodyId, ShapeDef, Circle) ShapeId
        +CreatePolygonShape(WorldId, BodyId, ShapeDef, Polygon) ShapeId
        +GetBodyEvents(WorldId) BodyEvents
    }

    class Body {
        +int Id
        +int SetIndex
        +int LocalIndex
        +BodyType Type
        +int HeadShapeId
        +int HeadContactKey
        +int HeadJointKey
        +int BodyMoveIndex
        +bool AutomaticMass
        +GetBody(World, int) Body
        +GetBodyTransformQuick(World, Body) Transform
    }

    class BodySim {
        <<struct>>
        +Transform Transform
        +FVector2 Center
        +FVector2 LocalCenter
        +FVector2 Force
        +FP Torque
        +FP Mass, InvMass
        +FP Inertia, InvInertia
        +FP LinearDamping, AngularDamping
        +FP GravityScale
        +int BodyId
    }

    class BodyState {
        <<struct>>
        +FVector2 LinearVelocity
        +FP AngularVelocity
        +FVector2 DeltaPosition
        +Rot DeltaRotation
    }

    class Shape {
        +int Id, BodyId
        +ShapeType Type
        +FP Density, Friction, Restitution
        +AABB AABB, FatAABB
        +Filter Filter
        +UnionShape Union
        +bool IsSensor
        +ComputeShapeAABB(Transform) AABB
        +ComputeShapeMass() MassData
        +CreatePolygonShape(World, Shape, int, int, ShapeDef, Polygon)
        +CreateCircleShape(World, Shape, int, int, ShapeDef, Circle)
    }

    class Contact {
        +int SetIndex, ColorIndex
        +int ShapeIdA, ShapeIdB
        +ContactFlags Flags
        +CreateContact(World, Shape, int, Shape, int)
        +DestroyContact(World, int, bool)
        +UpdateContact(World, ContactSim, Shape, Transform, ...)
    }

    class ContactSim {
        +int ContactId
        +int BodyIdA, BodyIdB
        +int ShapeIdA, ShapeIdB
        +Manifold Manifold
        +FP Friction, Restitution
        +ContactSimFlags SimFlags
    }

    class SolverSet {
        +int SetIndex
        +B2Array~BodySim~ Sims
        +B2Array~BodyState~ States
        +ContactArray Contacts
        +B2Array~JointSim~ Joints
        +B2Array~IslandSim~ Islands
    }

    class BroadPhase {
        +DynamicTree[] Trees
        +B2HashSet MoveSet
        +B2Array~int~ MoveArray
        +CreateProxy(BodyType, AABB, ulong, int, bool) int
        +MoveProxy(int, AABB)
        +UpdateBroadPhasePairs(World)$
    }

    class Solver {
        <<static>>
        +Solve(StepContext, Allocator)$
    }

    class ConstraintGraph {
        +GraphColor[] Colors
        +AddContactToGraph(World, ContactSim, Contact)
        +RemoveContactFromGraph(int, int)
    }

    World "1" *-- "1" BroadPhase
    World "1" *-- "1" ConstraintGraph
    World "1" *-- "*" Body : BodyArray
    World "1" *-- "*" Shape : ShapeArray
    World "1" *-- "*" Contact : ContactArray
    World "1" *-- "*" SolverSet : SolverSetArray
    SolverSet "1" *-- "*" BodySim : Sims
    SolverSet "1" *-- "*" BodyState : States
    SolverSet "1" *-- "*" ContactSim : Contacts
    Body "1" --> "*" Shape : HeadShapeId chain
    Body "1" --> "*" Contact : HeadContactKey chain
    Contact "1" --> "1" ContactSim
    Shape "1" --> "1" Body : BodyId
    Solver ..> SolverSet : reads Sims/States
    Solver ..> World : cached arrays
```

### 10.3 World.Step 时序图（单帧物理步进）

```mermaid
sequenceDiagram
    participant App as Application<br/>(FixedUpdate)
    participant W as World
    participant BP as BroadPhase
    participant C as Collide
    participant CS as ContactState
    participant S as Solver
    participant BJ as Burst Jobs
    participant Ev as Events

    App->>W: Step(worldId, dt=0.016, subSteps=4)
    activate W

    Note over W: 清空事件缓冲<br/>BodyMoveEventArray.Clear()<br/>ContactBeginArray.Clear() ...

    W->>W: SyncShapeAABBs(world)
    Note over W: 遍历 AwakeSet 所有 Body<br/>→ shape.ComputeShapeAABB()<br/>→ 更新 FatAABB<br/>→ BroadPhase.MoveProxy()

    W->>BP: UpdateBroadPhasePairs(world)
    activate BP
    Note over BP: 遍历 MoveArray<br/>→ DynamicTree.Query(AABB)<br/>→ 收集重叠对<br/>→ 过滤: 同体/已存在/分类位<br/>→ Contact.CreateContact()
    BP-->>W: 新接触已创建
    deactivate BP

    W->>C: Collide(context)
    activate C
    Note over C: 遍历 AwakeSet.Contacts<br/>→ AABB.Overlaps 检查<br/>→ Contact.UpdateContact()<br/>  → ManifoldFunc.CollideXXX()<br/>  → 生成 Manifold

    C->>CS: ProcessContactStateChanges(world)
    Note over CS: Disjoint → DestroyContact + ContactEndEvent<br/>StartedTouching → ContactBeginEvent<br/>StoppedTouching → ContactEndEvent

    C->>C: PrepareStepContext(world, context)
    Note over C: context.Sims = awakeSet.Sims<br/>context.States = awakeSet.States
    C-->>W: 碰撞检测完成
    deactivate C

    W->>S: Solver.Solve(context, TempJob)
    activate S

    loop subStep = 0..3 (4次子步进)
        S->>BJ: IntegrateVelocitiesJob.Schedule(bodyCount)
        activate BJ
        Note over BJ: [Burst 并行]<br/>重力积分 + 阻尼<br/>速度钳制
        BJ-->>S: Complete
        deactivate BJ

        Note over S: TODO: ContactSolver<br/>WarmStart → Solve → Relax

        S->>BJ: IntegratePositionsJob.Schedule(bodyCount)
        activate BJ
        Note over BJ: [Burst 并行]<br/>速度 → 位移增量<br/>角速度 → 旋转增量
        BJ-->>S: Complete
        deactivate BJ
    end

    S->>BJ: FinalizeBodiesJob.Schedule(bodyCount)
    activate BJ
    Note over BJ: [Burst 并行]<br/>应用 DeltaPosition/Rotation<br/>更新 Transform<br/>清零 Force/Torque
    BJ-->>S: Complete
    deactivate BJ

    S->>S: CopyBack NativeArray → B2Array
    S-->>W: 求解完成
    deactivate S

    W->>Ev: PopulateBodyMoveEvents(world)
    Note over Ev: 遍历 AwakeSet.Sims<br/>→ Push BodyMoveEvent<br/>{Transform, BodyId, FellAsleep}

    W-->>App: Step 完成
    deactivate W

    App->>W: GetBodyEvents(worldId)
    W-->>App: BodyEvents {MoveEvents, MoveCount}
    Note over App: 遍历 MoveEvents<br/>更新游戏对象位置/旋转
```

### 10.4 BroadPhase 碰撞对发现时序图

```mermaid
sequenceDiagram
    participant W as World.Step
    participant BP as BroadPhase
    participant DT as DynamicTree[]
    participant CB as QueryCallback
    participant CT as Contact

    W->>BP: UpdateBroadPhasePairs(world)
    activate BP

    Note over BP: seenPairs.Clear()<br/>newPairs.Clear()

    loop m = 0..moveCount-1 (每个移动代理)
        BP->>DT: GetUserData(proxyId)
        DT-->>BP: shapeIndexA

        BP->>BP: queryAABB = shapeA.FatAABB

        loop t = 0..BodyTypeCount (Static/Dynamic/Kinematic)
            Note over BP: 跳过 Static×Static

            BP->>DT: Trees[t].Query(queryAABB, maskBits, callback, ctx)
            activate DT

            loop 树节点遍历
                DT->>CB: callback(hitProxyId, hitShapeIndex, ctx)
                activate CB
                Note over CB: 跳过自身<br/>ShapePairKey 去重<br/>→ newPairs.Add(sA, sB)
                CB-->>DT: true (继续)
                deactivate CB
            end

            DT-->>BP: 查询完成
            deactivate DT
        end
    end

    BP->>BP: MoveArray.Clear() + MoveSet.Clear()

    loop i = 0..newPairs.Count-1 (每对候选碰撞)
        Note over BP: 过滤: 同体? 双Static?<br/>Filter 分类位匹配?<br/>已存在Contact?
        BP->>CT: Contact.CreateContact(world, shapeA, bodyIdA, shapeB, bodyIdB)
    end

    BP-->>W: 碰撞对更新完成
    deactivate BP
```

### 10.5 Solver 求解流程图

```mermaid
flowchart TD
    Start[Solver.Solve 入口] --> CheckCount{bodyCount == 0?}
    CheckCount -->|是| Return[返回]
    CheckCount -->|否| EnsureArrays[EnsureSolverArrays<br/>确保 NativeArray 容量]

    EnsureArrays --> CopyIn[复制 B2Array → NativeArray<br/>BodySim + BodyState]

    CopyIn --> SubLoop{subStep < subStepCount?}

    SubLoop -->|否| Finalize
    SubLoop -->|是| IntVel[IntegrateVelocitiesJob<br/><b>Burst 并行</b>]

    IntVel --> IntVelDetail["• 重力加速度积分<br/>• 线性/角阻尼<br/>• 最大速度钳制"]
    IntVelDetail --> Complete1[Job.Complete 同步]

    Complete1 --> TODO["TODO: ContactSolver<br/>• WarmStart 约束<br/>• Solve 迭代<br/>• Relax 松弛<br/>• Restitution 恢复"]

    TODO --> IntPos[IntegratePositionsJob<br/><b>Burst 并行</b>]
    IntPos --> IntPosDetail["• DeltaPosition += H × LinearVelocity<br/>• DeltaRotation = Integrate(ω)"]
    IntPosDetail --> SubLoop

    Finalize[FinalizeBodiesJob<br/><b>Burst 并行</b>] --> FinalDetail["• Center += DeltaPosition<br/>• Transform.Q = Normalize(DeltaRot × Q)<br/>• Transform.P = Center - Rotate(LocalCenter)<br/>• 清零 Force, Torque"]

    FinalDetail --> CopyBack[CopyBack NativeArray → B2Array]
    CopyBack --> Return

    style IntVel fill:#4CAF50,color:#fff
    style IntPos fill:#4CAF50,color:#fff
    style Finalize fill:#4CAF50,color:#fff
    style TODO fill:#FF9800,color:#fff
```

### 10.6 刚体数据三层分离类图

```mermaid
classDiagram
    class Body {
        <<class - 元数据>>
        +int Id
        +int SetIndex
        +int LocalIndex
        +BodyType Type
        +ushort Revision
        +int HeadShapeId
        +int HeadContactKey
        +int HeadJointKey
        +object UserData
        +bool AutomaticMass
    }

    class BodySim {
        <<struct - 求解器数据>>
        +Transform Transform
        +FVector2 Center
        +FVector2 LocalCenter
        +FVector2 Force
        +FP Torque
        +FP Mass
        +FP InvMass
        +FP Inertia
        +FP InvInertia
        +FP LinearDamping
        +FP AngularDamping
        +FP GravityScale
        +int BodyId
    }

    class BodyState {
        <<struct - 运动状态>>
        +FVector2 LinearVelocity
        +FP AngularVelocity
        +FVector2 DeltaPosition
        +Rot DeltaRotation
    }

    class SolverSet {
        +int SetIndex
        +B2Array~BodySim~ Sims
        +B2Array~BodyState~ States
    }

    class WorldBodyArray["World.BodyArray<br/>B2Array&lt;Body&gt;"]

    WorldBodyArray --> Body : index = bodyId
    SolverSet --> BodySim : index = body.LocalIndex
    SolverSet --> BodyState : index = body.LocalIndex
    Body ..> SolverSet : SetIndex → 定位所在集合
    Body ..> BodySim : LocalIndex → 定位 Sim 数据
    Body ..> BodyState : LocalIndex → 定位 State 数据

    note for Body "存储在 World.BodyArray\n按 bodyId 索引\n非求解器热数据"
    note for BodySim "存储在 SolverSet.Sims\n按 body.LocalIndex 索引\n求解器每帧读写"
    note for BodyState "存储在 SolverSet.States\n按 body.LocalIndex 索引\n速度/增量数据"
```

### 10.7 碰撞检测管线时序图

```mermaid
sequenceDiagram
    participant Shape as Shape
    participant AABB_C as AABB 计算
    participant BP as BroadPhase<br/>DynamicTree
    participant NP as 窄相碰撞<br/>ManifoldFunc
    participant Contact as Contact
    participant Graph as ConstraintGraph
    participant Solver as Solver

    Note over Shape,Solver: === 每帧碰撞检测管线 ===

    Shape->>AABB_C: ComputeShapeAABB(transform)
    AABB_C-->>Shape: AABB + FatAABB
    Shape->>BP: MoveProxy(proxyKey, FatAABB)

    BP->>BP: UpdateBroadPhasePairs()
    Note over BP: DynamicTree.Query<br/>→ 候选碰撞对

    BP->>Contact: CreateContact(shapeA, shapeB)
    Note over Contact: 分配 ContactSim<br/>加入 AwakeSet.Contacts

    Contact->>NP: UpdateContact()
    activate NP

    alt Circle × Circle
        NP->>NP: ManifoldFunc.CollideCircles()
    else Polygon × Circle
        NP->>NP: ManifoldFunc.CollidePolygonAndCircle()
    else Polygon × Polygon
        NP->>NP: ManifoldFunc.CollidePolygons()
    else Capsule × ...
        NP->>NP: ManifoldFunc.CollideCapsuleAndXXX()
    end

    NP-->>Contact: Manifold (接触点/法线/深度)
    deactivate NP

    Contact->>Graph: AddContactToGraph(color)
    Note over Graph: 图着色分配<br/>同色约束可并行

    Graph->>Solver: ContactConstraintFPW4[]
    Note over Solver: 4-Wide SIMD 约束求解<br/>WarmStart → Solve × N → Relax
```

### 10.8 事件系统数据流图

```mermaid
flowchart LR
    subgraph Step["World.Step()"]
        direction TB
        Clear["Clear 所有事件缓冲"]
        Collide["Collide()"]
        CSC["ProcessContactStateChanges()"]
        Solve["Solver.Solve()"]
        PME["PopulateBodyMoveEvents()"]

        Clear --> Collide --> CSC --> Solve --> PME
    end

    subgraph Events["事件缓冲区"]
        BME["BodyMoveEventArray<br/>BodyMoveEvent[]"]
        CBE["ContactBeginArray<br/>ContactBeginTouchEvent[]"]
        CEE["ContactEndArray<br/>ContactEndTouchEvent[]"]
        CHE["ContactHitArray<br/>ContactHitEvent[]"]
        SBE["SensorBeginEventArray<br/>SensorBeginTouchEvent[]"]
        SEE["SensorEndEventArray<br/>SensorEndTouchEvent[]"]
    end

    subgraph App["应用层读取"]
        GBE["GetBodyEvents()"]
        GCE["GetContactEvents()"]
        GSE["GetSensorEvents()"]
    end

    PME -->|Push| BME
    CSC -->|StartedTouching| CBE
    CSC -->|StoppedTouching/Disjoint| CEE
    CSC -->|ApproachSpeed > Threshold| CHE
    CSC -->|Sensor + StartedTouching| SBE
    CSC -->|Sensor + StoppedTouching| SEE

    BME --> GBE
    CBE --> GCE
    CEE --> GCE
    CHE --> GCE
    SBE --> GSE
    SEE --> GSE

    GBE -->|"Memory&lt;BodyMoveEvent&gt;"| ReadLoop["遍历更新<br/>游戏对象 Transform"]
    GCE -->|"Memory spans"| ContactHandle["处理接触回调"]
    GSE -->|"Memory spans"| SensorHandle["处理传感器触发"]
```

### 10.9 SolverSet 集合管理状态图

```mermaid
stateDiagram-v2
    [*] --> Created: CreateBody()

    state "StaticSet (0)" as Static {
        note right of Static: 静态刚体\n不参与求解\n不移动
    }

    state "DisabledSet (1)" as Disabled {
        note right of Disabled: 禁用刚体\n完全跳过
    }

    state "AwakeSet (2)" as Awake {
        note right of Awake: 活跃刚体\n每帧求解\n产生 MoveEvent
    }

    state "SleepingSet (3+)" as Sleeping {
        note right of Sleeping: 睡眠岛屿\n跳过求解\n省 CPU
    }

    Created --> Static: type == StaticBody
    Created --> Awake: type == DynamicBody

    Awake --> Sleeping: 岛屿内所有体\n速度 < 阈值\n持续 N 帧
    Sleeping --> Awake: 被碰撞唤醒\n或施加力/冲量

    Awake --> Disabled: SetBodyEnabled(false)
    Disabled --> Awake: SetBodyEnabled(true)

    Sleeping --> Disabled: SetBodyEnabled(false)
    Disabled --> Sleeping: SetBodyEnabled(true)\n(保持睡眠)
```

---

*文档生成时间: 2026-03-11 | FixedBox2DV3 — 定点数 Box2D v3 物理引擎*
