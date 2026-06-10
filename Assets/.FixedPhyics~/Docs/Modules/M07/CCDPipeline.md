# CCDPipeline (CCD 管线集成)

> 所属模块: [M07 CCD/TOI](../Module_07_CCD_TOI.md)  
> 目标文件: `Systems/CCDSystem.cs`  
> 参考: `Box2dSource/src/solver.c` (continuous collision section)  
> 特性: `[BurstCompile]`, IJob (单线程, 每 bullet 顺序处理)

## 职责

在 FinalizePositions 后, 对 bullet/fast body 执行 CCD:
1. 收集需要 CCD 的 body
2. 对每个 body 执行 TOI, 找到最早碰撞
3. 回退到 TOI 时刻, 执行碰撞响应

---

## 1. IsFast 自动检测 (在 FinalizePositions 中)

```csharp
/// <summary>
/// FinalizeBodyJob 中检测 fast body。
/// 在 delta → transform 之后:
///   displacement = Center - Center0
///   if |displacement|² > maxExtent² * 4 → IsFast = true
/// maxExtent: body 最大 shape 的 AABB 半径。
/// IsBullet body 总是标记为需要 CCD。
/// </summary>
```

---

## 2. CCDSystem 流程

```csharp
/// <summary>
/// [BurstCompile] CCD 系统。管线 Step #10。
/// 仅在 PhysicsSettings.EnableContinuous == true 时执行。
/// </summary>
[BurstCompile]
public struct CCDJob : IJob
{
    // 输入
    public NativeArray<int> BulletBodyIndices;   // IsBullet || IsFast 的 body 列表
    public int BulletCount;
    
    [NativeDisableUnsafePtrRestriction] public BodyStateSoA* BodyStates;
    [NativeDisableUnsafePtrRestriction] public BodySimSoA* BodySims;    // 帧起始变换 (PosX/Y/RotC/RotS)
    [NativeDisableUnsafePtrRestriction] public BodyColdData* ColdData;  // LocalCenter
    [NativeDisableUnsafePtrRestriction] public ShapeStore* Shapes;
    [NativeDisableUnsafePtrRestriction] public ContactStore* Contacts;
    
    public PhysicsSettings Settings;

    /// <summary>
    /// 对每个 bullet body:
    /// 1. 构建 Sweep (Center0/Rotation0 → Center/Rotation)
    /// 2. 扩展 AABB 包含整条轨迹 → BroadPhase 查询候选
    /// 3. 对每个候选 shape pair 计算 TOI
    /// 4. 取最小 t*
    /// 5. 回退 body 到 t* → GetSweepTransform(sweep, t*)
    /// 6. 更新 body transform, 清除 IsFast
    /// </summary>
    public void Execute();
}
```

---

## 3. 详细步骤

### Step 1: 构建 Sweep

```csharp
/// <summary>
/// 从 BodySimSoA (帧起始变换) + BodyColdData (LocalCenter) + 当前 ECS PhysTransform
/// 构建 Sweep。不在 BodyColdData 中冗余存储 Center0/Rotation0。
/// 
/// 数据来源:
///   LocalCenter → BodyColdData.LocalCenterX/Y (创建时设定, 低频变更)
///   C1 (帧起始 COM) → 从 BodySimSoA.PosX/Y + Rot(BodySimSoA.RotC/RotS, LocalCenter) 计算
///   Q1 (帧起始旋转) → BodySimSoA.RotC/RotS (Gather 时从 ECS PhysTransform 拷贝)
///   C2 (当前 COM) → 从 ECS PhysTransform (Scatter 后已更新) + Rot(Rotation, LocalCenter) 计算
///   Q2 (当前旋转) → ECS PhysTransform.RotC/RotS
/// 
/// 性能: bullet 数 ≤20, 每 body 额外 Rot*LocalCenter ~10 cycle, 总计 ~200 cycle 可忽略。
/// </summary>
int entityIdx = bodySims->SimToEntity[simIdx];
FVector2 localCenter = new FVector2(coldData[entityIdx].LocalCenterX, coldData[entityIdx].LocalCenterY);

// 帧起始变换 (从 BodySimSoA, Gather 时快照)
FRot rot0 = new FRot(bodySims->RotC[simIdx], bodySims->RotS[simIdx]);
FVector2 pos0 = new FVector2(bodySims->PosX[simIdx], bodySims->PosY[simIdx]);
FVector2 center0 = pos0 + FMath.Rotate(rot0, localCenter);

// 当前变换 (从 ECS PhysTransform, Scatter 后已更新)
ref PhysTransform xf = ref GetTransformFromEntity(entityIdx);
FRot rot1 = new FRot(xf.RotC, xf.RotS);
FVector2 center1 = new FVector2(xf.PosX, xf.PosY) + FMath.Rotate(rot1, localCenter);

Sweep sweep = new Sweep
{
    LocalCenter = localCenter,
    C1 = center0,    // 帧起始 COM (从 BodySimSoA 计算)
    C2 = center1,    // 当前 COM (从 ECS PhysTransform 计算)
    Q1 = rot0,       // 帧起始旋转 (BodySimSoA)
    Q2 = rot1,       // 当前旋转 (ECS PhysTransform)
};
```

### Step 2: 扩展 AABB

```csharp
// 轨迹 AABB = Union(AABB at t=0, AABB at t=1), 加 margin
AABB sweepAABB = ComputeSweepAABB(shape, sweep);
```

### Step 3: BroadPhase 查询

使用扩展 AABB 查询 BroadPhase tree, 获取候选碰撞 shape。
仅查询非 Sensor、非自身 body 的 shape。

### Step 4: TOI 计算

```csharp
FP minTOI = FP.One;
int hitShapeIndex = -1;

foreach (candidateShape in candidates)
{
    TOIInput input = new TOIInput
    {
        ProxyA = MakeDistanceProxy(bulletShape),
        ProxyB = MakeDistanceProxy(candidateShape),
        SweepA = bulletSweep,
        SweepB = MakeStaticSweep(candidateBody), // 非 bullet body 视为静止
        TMax = minTOI,  // 剪枝: 只查更早的碰撞
    };
    
    TOIOutput output = DistanceFunc.TimeOfImpact(input);
    
    if (output.State == TOIState.Hit && output.T < minTOI)
    {
        minTOI = output.T;
        hitShapeIndex = candidateShapeIndex;
    }
}
```

### Step 5: 回退

```csharp
if (minTOI < FP.One)
{
    Transform toiTransform = DistanceFunc.GetSweepTransform(bulletSweep, minTOI);
    bodyStates->SetTransform(i, toiTransform);
    
    // 速度也需要缩放 (optional: 保持速度不变, 让下帧 solver 处理)
    // 或: 在 TOI 点执行一次碰撞响应 (简化版: 速度反射)
}
```

### Step 6: 清除标志

```csharp
/// <summary>
/// IsFast 存储在 BodySimSoA (瞬态), 不在 BodyColdData 中。
/// FinalizePositions (#09) 设置, CCD (#10) 读取后清零。
/// </summary>
bodySims->IsSpeedCapped[simIdx] = 0;  // 清零 (IsSpeedCapped 兼作 IsFast 标记)
```

---

## 4. 候选 body 的 Sweep 处理

| 候选类型 | Sweep 构建 |
|---------|-----------|
| Static body | C1=C2=当前位置, Q1=Q2=当前旋转 (不动) |
| Dynamic (非 bullet) | C1=Center0, C2=Center, Q1=Rotation0, Q2=Rotation (完整 Sweep) |
| Dynamic (也是 bullet) | 跳过 (避免 bullet-bullet 双重 CCD) |
| Sleeping body | 已被 BroadPhase 唤醒, 但 Center0==Center (无位移) |

---

## 5. 碰撞响应策略

两种策略可选:

### 策略 A: 仅回退位置 (简单, Box2D v3 风格)

回退到 TOI 位置, 不修改速度。下帧 BroadPhase + NarrowPhase + Solver 自然处理该碰撞。

优点: 简单, 不破坏 TGS 求解
缺点: 可能在 TOI 点产生微小穿透 (Solver 下帧修正)

### 策略 B: 回退 + 碰撞响应 (精确)

在 TOI 点计算碰撞 Manifold, 施加反弹冲量。

优点: 立即反弹, 无穿透
缺点: 复杂, 可能与 Solver 冲突

**推荐**: 策略 A (与 Box2D v3 一致), 除非穿透问题明显。

---

## 6. 性能注意

| 方面 | 说明 |
|------|------|
| 单线程 IJob | bullet 之间可能共享候选, 不易并行 |
| TOI 剪枝 | `TMax = minTOI` 每次缩小搜索范围 |
| 候选数限制 | 建议每 bullet 最多 50 候选, 超限跳过 |
| 每帧 bullet 限制 | 建议最多 20 bullet body, 超限按距离排序截断 |
| 总开销上限 | 20 × 50 = 1000 TOI ≈ 2-5ms (上限, 通常远少) |
