# JointTypes (关节类型定义 — Per-Type SoA 架构)

> 所属模块: [M05 JointConstraints](../Module_05_JointConstraints.md)  
> 目标文件: `Joints/JointTypes.cs`  
> 复用: `FixedBox2DV3/Dynamics/JointTypes.cs` (~421行), `JointSim.cs` (~88行)  
> 特性: 全部 blittable unmanaged, `[StructLayout]`  
> 架构: **GlobalJointBlock + Per-Type SoA** (GlobalJointBlock 承载扁平 jointId/jointKey 拓扑; 7 种 Per-Type SoA 取代 JointSim + JointUnion, 详见 [JointStore.md](../Infrastructure/JointStore.md))

## 职责

定义关节类型枚举、7 种关节的 **Per-Type SoA 容器** struct、关节定义 (Def) struct、awake/per-type 路由用 PackedJointRef。body/island 链表由 `GlobalJointBlock` 的扁平 `jointId/jointKey` 维护。

### 架构变更 (JointUnion → Per-Type SoA)

- **已废弃**: `JointSim` (AoS 含 JointUnion ~400B) — 被 Per-Type SoA 替代
- **已废弃**: `JointUnion` (`[StructLayout(Explicit)]` 联合体) — 被 7 个独立 SoA 容器替代
- **新增**: `DistanceJointSoA`, `RevoluteJointSoA`, ... 等 7 种 Per-Type SoA 容器
- **新增**: `PackedJointRef` — awake 枚举与 per-type 分发引用 (4B 紧凑编码; 不用于 body/island 链表)
- **保留**: `JointType` 枚举、`JointDef` + 各类型专用 Def (不变)

---

## 1. JointType 枚举

```csharp
/// <summary>
/// 关节类型枚举。与 Box2D v3 JointType 对齐。
/// 用于 JointHandle 编码 (3 bit)、PackedJointRef 编码、Per-Type Pool 分发。
/// body/island 拓扑使用 GlobalJointBlock 的扁平 jointId/jointKey。
/// </summary>
public enum JointType : byte
{
    Distance  = 0,
    Motor     = 1,
    Mouse     = 2,
    Prismatic = 3,
    Revolute  = 4,
    Weld      = 5,
    Wheel     = 6,
    Count     = 7,
}
```

---

## 2. Per-Type SoA 容器 (取代 JointSim + JointUnion)

每种关节类型定义独立的 SoA 容器 struct。所有字段为指针数组, 第 i 个元素对应 PoolLocalIndex = i 的关节。

### 4 层 SoA 模式 (所有类型统一)

```
Per-Type SoA 容器:
  ├── 配置层 (创建时写入, 运行时可修改)
  │     关节参数: Length, Hertz, Angles, MotorSpeed, ...
  │     局部锚点: LocalAnchorAX/AY, LocalAnchorBX/BY
  │
  ├── 缓存 Body 层 (创建时复制, Revision 脏刷新)
  │     InvMassA/B, InvIA/IB, LocalCenterAX/AY/BX/BY
  │     CachedRevA, CachedRevB
  │
  ├── Prepare 层 (每帧 Prepare 时计算写入)
  │     AnchorAX/AY/BX/BY (世界锚点)
  │     AxialMass, EffectiveMass 等有效质量
  │     Softness 参数 (SoftBias, SoftMassScale, SoftImpulseScale)
  │     BodySoAIdxA/B (Solve 时 Gather/Scatter 速度)
  │
  └── 冲量层 (Solve 读写, 跨帧暖启动)
        Impulse, LowerImpulse, UpperImpulse, MotorImpulse, ...
```

### 2.1 DistanceJointSoA

```csharp
/// <summary>
/// 距离关节 Per-Type SoA 容器。
/// 约束: 两 body 锚点间距离 = Length。
/// DOF: 1 (距离), 可选弹簧 + 距离限制。
/// </summary>
public unsafe struct DistanceJointSoA
{
    // ═══ 配置 (创建时写入) ═══
    public long* LocalAnchorAX, * LocalAnchorAY;  // body A 局部锚点 (Q31.32)
    public long* LocalAnchorBX, * LocalAnchorBY;  // body B 局部锚点
    public long* Lengths;                          // 目标距离
    public long* MinLengths;                       // 距离下限
    public long* MaxLengths;                       // 距离上限
    public long* HertzValues;                      // 弹簧频率
    public long* DampingRatios;                    // 弹簧阻尼
    public byte* EnableSpring;                     // 弹簧开关
    public byte* EnableLimit;                      // 限制开关

    // ═══ 缓存 Body (创建时复制, Revision 脏刷新) ═══
    public long* InvMassA, * InvMassB;             // 逆质量 (Q31.32)
    public long* InvIA, * InvIB;                   // 逆惯性
    public long* LocalCenterAX, * LocalCenterAY;   // body A 局部质心
    public long* LocalCenterBX, * LocalCenterBY;   // body B 局部质心
    public ushort* CachedRevA, * CachedRevB;       // 缓存时 mass revision

    // ═══ Prepare 计算 (每帧写入) ═══
    public long* AnchorAX, * AnchorAY;             // 世界锚点 A
    public long* AnchorBX, * AnchorBY;             // 世界锚点 B
    public long* DeltaX, * DeltaY;                 // 分离向量 (归一化)
    public long* DeltaCenterX, * DeltaCenterY;     // 质心差
    public long* AxialMass;                        // 轴向有效质量
    public long* SoftBias;                         // Softness 偏置
    public long* SoftMassScale;                    // Softness 质量缩放
    public long* SoftImpulseScale;                 // Softness 冲量缩放
    public int*  BodySoAIdxA, * BodySoAIdxB;       // BodyStateSoA 索引

    // ═══ 冲量 (Solve 读写, 跨帧暖启动) ═══
    public long* Impulses;                         // 距离约束冲量
    public long* LowerImpulses;                    // 下限冲量
    public long* UpperImpulses;                    // 上限冲量
}
```

### 2.2 RevoluteJointSoA

```csharp
/// <summary>
/// 铰链关节 Per-Type SoA 容器。
/// 约束: 两 body 锚点重合 (2D linear) + 可选角度限制/马达 (1D angular)。
/// DOF: 2 linear + 1 angular + 1 motor + 2 limits。
/// </summary>
public unsafe struct RevoluteJointSoA
{
    // ═══ 配置 ═══
    public long* LocalAnchorAX, * LocalAnchorAY;
    public long* LocalAnchorBX, * LocalAnchorBY;
    public long* ReferenceAngles;                  // 创建时参考角度差
    public long* LowerAngles;                      // 角度下限
    public long* UpperAngles;                      // 角度上限
    public long* MotorSpeeds;                      // 马达目标速度 (rad/s)
    public long* MaxMotorTorques;                  // 马达最大扭矩
    public byte* EnableLimit;                      // 角度限制开关
    public byte* EnableMotor;                      // 马达开关
    public byte* EnableSpring;                     // 弹簧柔性开关

    // ═══ 缓存 Body ═══
    public long* InvMassA, * InvMassB;
    public long* InvIA, * InvIB;
    public long* LocalCenterAX, * LocalCenterAY;
    public long* LocalCenterBX, * LocalCenterBY;
    public ushort* CachedRevA, * CachedRevB;

    // ═══ Prepare 计算 ═══
    public long* AnchorAX, * AnchorAY;
    public long* AnchorBX, * AnchorBY;
    public long* DeltaCenterX, * DeltaCenterY;
    public long* AxialMass;                        // 角度方向有效质量
    public long* LinearSoftBias, * LinearSoftMassScale, * LinearSoftImpulseScale;
    public long* AngularSoftBias, * AngularSoftMassScale, * AngularSoftImpulseScale;
    public int*  BodySoAIdxA, * BodySoAIdxB;
    public long* CurrentAngles;                    // 当前相对角度 (Prepare 计算)

    // ═══ 冲量 ═══
    public long* ImpulseX, * ImpulseY;             // 线性约束冲量 (2D)
    public long* MotorImpulses;                    // 马达冲量
    public long* LowerImpulses;                    // 角度下限冲量
    public long* UpperImpulses;                    // 角度上限冲量
}
```

### 2.3 PrismaticJointSoA

```csharp
/// <summary>
/// 滑轨关节 Per-Type SoA 容器。
/// 约束: 沿轴向平移 + 垂直方向锁定 + 可选平移限制/马达。
/// DOF: 1 translation + 1 perpendicular + 1 angular + 1 motor + 2 limits。
/// </summary>
public unsafe struct PrismaticJointSoA
{
    // ═══ 配置 ═══
    public long* LocalAnchorAX, * LocalAnchorAY;
    public long* LocalAnchorBX, * LocalAnchorBY;
    public long* LocalAxisAX, * LocalAxisAY;       // body A 局部滑动轴
    public long* ReferenceAngles;
    public long* LowerTranslations;                // 平移下限
    public long* UpperTranslations;                // 平移上限
    public long* MotorSpeeds;
    public long* MaxMotorForces;
    public byte* EnableLimit;
    public byte* EnableMotor;
    public byte* EnableSpring;

    // ═══ 缓存 Body ═══
    public long* InvMassA, * InvMassB;
    public long* InvIA, * InvIB;
    public long* LocalCenterAX, * LocalCenterAY;
    public long* LocalCenterBX, * LocalCenterBY;
    public ushort* CachedRevA, * CachedRevB;

    // ═══ Prepare 计算 ═══
    public long* AnchorAX, * AnchorAY;
    public long* AnchorBX, * AnchorBY;
    public long* AxisX, * AxisY;                   // 世界滑动轴
    public long* PerpX, * PerpY;                   // 世界垂直轴
    public long* PerpMass;                         // 垂直方向有效质量
    public long* AxialMass;                        // 轴向有效质量
    public long* SoftBias, * SoftMassScale, * SoftImpulseScale;
    public int*  BodySoAIdxA, * BodySoAIdxB;
    public long* Translation;                      // 当前平移量 (Prepare 计算)

    // ═══ 冲量 ═══
    public long* ImpulseX, * ImpulseY;             // 线性约束冲量 (perp + angular)
    public long* MotorImpulses;
    public long* LowerImpulses;
    public long* UpperImpulses;
}
```

### 2.4 WeldJointSoA

```csharp
/// <summary>
/// 焊接关节 Per-Type SoA 容器。
/// 约束: 刚性连接 (2D linear + 1D angular = 3 DOF)。可配置柔性。
/// 无分支: 固定 3 约束, SIMD 友好。
/// </summary>
public unsafe struct WeldJointSoA
{
    // ═══ 配置 ═══
    public long* LocalAnchorAX, * LocalAnchorAY;
    public long* LocalAnchorBX, * LocalAnchorBY;
    public long* ReferenceAngles;
    public long* LinearHertz, * LinearDampingRatios;
    public long* AngularHertz, * AngularDampingRatios;

    // ═══ 缓存 Body ═══
    public long* InvMassA, * InvMassB;
    public long* InvIA, * InvIB;
    public long* LocalCenterAX, * LocalCenterAY;
    public long* LocalCenterBX, * LocalCenterBY;
    public ushort* CachedRevA, * CachedRevB;

    // ═══ Prepare 计算 ═══
    public long* AnchorAX, * AnchorAY;
    public long* AnchorBX, * AnchorBY;
    public long* DeltaCenterX, * DeltaCenterY;
    public long* LinearSoftBias, * LinearSoftMassScale, * LinearSoftImpulseScale;
    public long* AngularSoftBias, * AngularSoftMassScale, * AngularSoftImpulseScale;
    public int*  BodySoAIdxA, * BodySoAIdxB;

    // ═══ 冲量 ═══
    public long* ImpulseX, * ImpulseY;             // 线性冲量 (2D)
    public long* AngularImpulses;                  // 角度冲量
}
```

### 2.5 WheelJointSoA

```csharp
/// <summary>
/// 车轮关节 Per-Type SoA 容器。
/// 约束: 垂直方向 + 轴向弹簧 + 可选马达。
/// DOF: 1 perpendicular + 1 axial spring + 1 motor。
/// </summary>
public unsafe struct WheelJointSoA
{
    // ═══ 配置 ═══
    public long* LocalAnchorAX, * LocalAnchorAY;
    public long* LocalAnchorBX, * LocalAnchorBY;
    public long* LocalAxisAX, * LocalAxisAY;
    public long* MotorSpeeds;
    public long* MaxMotorTorques;
    public long* HertzValues;                      // 弹簧频率
    public long* DampingRatios;                    // 弹簧阻尼
    public byte* EnableMotor;
    public byte* EnableSpring;
    public byte* EnableLimit;
    public long* LowerTranslations;
    public long* UpperTranslations;

    // ═══ 缓存 Body ═══
    public long* InvMassA, * InvMassB;
    public long* InvIA, * InvIB;
    public long* LocalCenterAX, * LocalCenterAY;
    public long* LocalCenterBX, * LocalCenterBY;
    public ushort* CachedRevA, * CachedRevB;

    // ═══ Prepare 计算 ═══
    public long* AnchorAX, * AnchorAY;
    public long* AnchorBX, * AnchorBY;
    public long* AxisX, * AxisY;
    public long* PerpX, * PerpY;
    public long* PerpMass;
    public long* AxialMass;
    public long* SpringSoftBias, * SpringSoftMassScale, * SpringSoftImpulseScale;
    public int*  BodySoAIdxA, * BodySoAIdxB;

    // ═══ 冲量 ═══
    public long* PerpImpulses;                     // 垂直冲量
    public long* AxialImpulses;                    // 轴向弹簧冲量
    public long* MotorImpulses;                    // 马达冲量
    public long* LowerImpulses;
    public long* UpperImpulses;
}
```

### 2.6 MotorJointSoA

```csharp
/// <summary>
/// 位置/旋转马达 Per-Type SoA 容器。
/// 约束: 驱动 body B 到 body A 的目标偏移位置和角度。
/// DOF: 2 linear + 1 angular, 无分支, SIMD 友好。
/// </summary>
public unsafe struct MotorJointSoA
{
    // ═══ 配置 ═══
    public long* LinearOffsetX, * LinearOffsetY;   // 目标线性偏移
    public long* AngularOffsets;                   // 目标角度偏移
    public long* MaxForces;                        // 最大线性力
    public long* MaxTorques;                       // 最大扭矩
    public long* CorrectionFactors;                // 位置校正因子

    // ═══ 缓存 Body ═══
    public long* InvMassA, * InvMassB;
    public long* InvIA, * InvIB;
    public long* LocalCenterAX, * LocalCenterAY;
    public long* LocalCenterBX, * LocalCenterBY;
    public ushort* CachedRevA, * CachedRevB;

    // ═══ Prepare 计算 ═══
    public long* DeltaCenterX, * DeltaCenterY;     // 当前位置误差
    public long* DeltaAngles;                      // 当前角度误差
    public long* LinearSoftBias, * LinearSoftMassScale, * LinearSoftImpulseScale;
    public long* AngularSoftBias, * AngularSoftMassScale, * AngularSoftImpulseScale;
    public int*  BodySoAIdxA, * BodySoAIdxB;

    // ═══ 冲量 ═══
    public long* ImpulseX, * ImpulseY;             // 线性冲量 (2D)
    public long* AngularImpulses;                  // 角度冲量
}
```

### 2.7 MouseJointSoA

```csharp
/// <summary>
/// 鼠标拖拽关节 Per-Type SoA 容器。
/// 约束: 将 body B 拉向世界目标点 (仅 body B, 无 body A)。
/// DOF: 2 linear, 无分支, SIMD 友好。
/// 特殊: 无 useBias 参数, 硬约束。Body A 侧缓存数据为 0 (static world anchor)。
/// </summary>
public unsafe struct MouseJointSoA
{
    // ═══ 配置 ═══
    public long* TargetAX, * TargetAY;             // 世界目标点 (可每帧修改)
    public long* LocalAnchorBX, * LocalAnchorBY;   // body B 局部锚点
    public long* HertzValues;
    public long* DampingRatios;
    public long* MaxForces;

    // ═══ 缓存 Body (仅 B, A 为世界固定点) ═══
    public long* InvMassB;
    public long* InvIB;
    public long* LocalCenterBX, * LocalCenterBY;
    public ushort* CachedRevB;

    // ═══ Prepare 计算 ═══
    public long* AnchorBX, * AnchorBY;             // 世界锚点 B
    public long* SoftBias, * SoftMassScale, * SoftImpulseScale;
    public int*  BodySoAIdxB;                      // 仅 body B 索引

    // ═══ 冲量 ═══
    public long* ImpulseX, * ImpulseY;             // 线性冲量 (2D)
}
```

---

## 3. 各类型 SoA 字段大小汇总

| 类型 | 配置 | 缓存 Body | Prepare | 冲量 | 指针数 | 合计/slot |
|------|------|----------|---------|------|-------|----------|
| Distance | 9 fields (58B) | 10 fields (68B) | 14 fields (104B) | 3 fields (24B) | 36 | **~254B** |
| Revolute | 11 fields (75B) | 10 fields (68B) | 14 fields (108B) | 5 fields (40B) | 40 | **~291B** |
| Prismatic | 13 fields (83B) | 10 fields (68B) | 15 fields (112B) | 5 fields (40B) | 43 | **~303B** |
| Weld | 8 fields (56B) | 10 fields (68B) | 12 fields (96B) | 3 fields (24B) | 33 | **~244B** |
| Wheel | 13 fields (83B) | 10 fields (68B) | 13 fields (100B) | 5 fields (40B) | 41 | **~291B** |
| Motor | 6 fields (48B) | 10 fields (68B) | 11 fields (88B) | 3 fields (24B) | 30 | **~228B** |
| Mouse | 5 fields (40B) | 5 fields (36B) | 7 fields (56B) | 2 fields (16B) | 19 | **~148B** |

注: "合计/slot" 为逻辑数据大小, 不含指针本身的存储 (指针为一次性 per-pool 开销)。

---

## 4. JointDef (创建参数, 不变)

### 基础 JointDef

```csharp
/// <summary>
/// 关节创建基础参数。每种关节的专用 Def 在此基础上扩展。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct JointDef
{
    public JointType Type;
    public BodyHandle BodyIdA;
    public BodyHandle BodyIdB;
    public bool CollideConnected;  // 连接的 body 是否碰撞 (默认 false)
}
```

### 专用 Def (示例: DistanceJointDef)

```csharp
/// <summary>
/// 距离关节创建参数。
/// 创建时将 Def 中的配置字段写入 DistanceJointSoA 的配置层,
/// 同时从 Body 读取 InvMass/InvI/LocalCenter 写入缓存 Body 层。
/// </summary>
public struct DistanceJointDef
{
    public BodyHandle BodyIdA;
    public BodyHandle BodyIdB;
    public FVector2 LocalAnchorA;
    public FVector2 LocalAnchorB;
    public FP Length;
    public bool EnableSpring;
    public FP Hertz;
    public FP DampingRatio;
    public bool EnableLimit;
    public FP MinLength;
    public FP MaxLength;
    public bool CollideConnected;

    /// <summary>返回默认值的工厂方法</summary>
    public static DistanceJointDef Default();
}
```

每种关节都有对应的 `*JointDef` + `Default()` 工厂方法。

---

## 5. 与旧方案对比

| | JointUnion (旧) | Per-Type SoA (新) |
|--|-----|-----|
| 存储 | `JointSim*` (AoS, ~400B/slot, union 浪费) | 7 × `XxxJointSoA` (SoA, 按实际大小) |
| 内存效率 | Distance 占 400B (实际 120B, 70% 浪费) | Distance 占 ~254B (零浪费) |
| SIMD | 不可能 (union 字段含义不同) | Stage A: WarmStart 使用 `JointConstraintFPW4`; Solve 保持标量 |
| Type Switch | Solve 每个关节 switch | Stage A 保留; Stage B 通过 Per-Type batch 消除 |
| Body 数据 | 每帧 Prepare 从 ECS 读 | 缓存在 Joint SoA, Revision 脏刷新 |
| 复杂度 | 1 个池, 简单 | 7 个池, 管理复杂度增加 |
