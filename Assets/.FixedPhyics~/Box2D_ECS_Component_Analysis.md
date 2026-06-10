# Box2D v3 -> ECS 架构组件拆分分析文档

> 基于 `Box2dSource/` (Box2D v3.x, C 语言实现) 的完整源码分析  
> 目标：将 Box2D 的面向对象/面向数据结构架构，拆分为 ECS (Entity-Component-System) 的 Component 设计

---

## 一、源码架构概览

Box2D v3 内部已经采用了**面向数据的设计 (DOD)**，将同类数据存放在连续数组中（SolverSet），与传统 OOP 版本有很大区别。核心数据结构分为：

| 原始结构 | 源文件 | 职责 |
|---------|--------|------|
| `b2Body` | `src/body.h` | 刚体元数据（索引、链表指针、睡眠等） |
| `b2BodySim` | `src/body.h` | 刚体仿真数据（变换、质心、力、惯量等） |
| `b2BodyState` | `src/body.h` | 求解器状态（速度、增量位移/旋转） |
| `b2Shape` | `src/shape.h` | 碰撞形状（几何体、材质、AABB、滤波器） |
| `b2Joint` / `b2JointSim` | `src/joint.h` | 关节元数据 + 仿真数据 |
| `b2Contact` / `b2ContactSim` | `src/contact.h` | 接触点元数据 + 仿真数据 |
| `b2Island` | `src/island.h` | 岛屿（连通分量，用于睡眠/并行） |
| `b2Sensor` | `src/sensor.h` | 传感器重叠检测 |
| `b2BroadPhase` | `src/broad_phase.h` | 宽相位碰撞检测（动态AABB树） |
| `b2ConstraintGraph` | `src/constraint_graph.h` | 约束图着色（并行求解） |

---

## 二、ECS Component 拆分总览

共拆分出 **8 大类、36 个 Component**，按物理计算流程中的职责进行分组。

### 分类统计

| 分类 | Component 数量 | 物理阶段 |
|------|:---:|------|
| 1. 刚体变换与位置 | 4 | 积分、碰撞检测、求解器 |
| 2. 刚体物理属性 | 9 | 力的累积、速度积分、睡眠 |
| 3. 碰撞形状 | 8 | 宽/窄相位碰撞检测 |
| 4. 关节基础 | 3 | 约束求解 |
| 5. 特定关节类型 | 6 | 特定约束求解 |
| 6. 接触/碰撞 | 4 | 碰撞响应、冲量求解 |
| 7. 岛屿与求解器 | 1 | 岛屿分割、睡眠判定 |
| 8. 传感器 | 1 | 传感器重叠事件 |
| **合计** | **36** | |

---

## 三、各 Component 详细说明

---

### 第 1 类：刚体变换与位置（Body Transform & Position）

> 涉及物理阶段：位置积分、碰撞检测 Transform 查询、TOI（连续碰撞检测）

#### 1.1 `PhysicsTransform`

| 字段 | 类型 | 说明 |
|------|------|------|
| position | Vec2 | 刚体原点的世界空间位置 |
| rotation | Rot (cos, sin) | 刚体的世界空间旋转 |

- **来源**: `b2BodySim.transform`
- **物理作用**: 每个物体在世界中的位姿。碰撞检测使用此变换将局部空间形状转换到世界空间；渲染系统也从此读取位置。
- **求解器流程**: 积分阶段结束后写入；碰撞检测、渲染同步时读取。

---

#### 1.2 `CenterOfMass`

| 字段 | 类型 | 说明 |
|------|------|------|
| center | Vec2 | 当前帧质心世界位置 |
| center0 | Vec2 | 上一帧质心世界位置（用于 TOI） |
| localCenter | Vec2 | 质心相对于刚体原点的局部偏移 |
| rotation0 | Rot | 上一帧旋转（用于 TOI） |

- **来源**: `b2BodySim.center, center0, localCenter, rotation0`
- **物理作用**: 求解器以质心为参考点进行速度积分和约束求解。`center0` 和 `rotation0` 用于连续碰撞检测（CCD/TOI）的扫掠插值。
- **求解器流程**: 每步开始时保存上一帧值；积分时更新当前帧值；TOI 阶段读取两帧数据做时间插值。

---

#### 1.3 `PhysicsVelocity`

| 字段 | 类型 | 说明 |
|------|------|------|
| linearVelocity | Vec2 | 线速度 (m/s) |
| angularVelocity | float | 角速度 (rad/s) |

- **来源**: `b2BodyState.linearVelocity, angularVelocity`
- **物理作用**: 求解器的核心输入/输出。约束求解器通过施加冲量修改速度；速度积分阶段利用力/力矩更新速度。
- **求解器流程**: 速度积分阶段写入 -> 约束求解阶段读写 -> 位置积分阶段读取。

---

#### 1.4 `DeltaTransform`

| 字段 | 类型 | 说明 |
|------|------|------|
| deltaPosition | Vec2 | 本步增量位移 |
| deltaRotation | Rot | 本步增量旋转 |

- **来源**: `b2BodyState.deltaPosition, deltaRotation`
- **物理作用**: 使用增量位移而非绝对位置可减少远离原点时的浮点精度损失。静态物体的增量旋转始终为单位旋转 `{1,0}`，避免求解器中的分支。
- **求解器流程**: 位置积分阶段累加；步骤结束后应用到 `PhysicsTransform`。

---

### 第 2 类：刚体物理属性（Body Physical Properties）

> 涉及物理阶段：力累积、速度积分、睡眠判定、CCD

#### 2.1 `BodyType`

| 字段 | 类型 | 说明 |
|------|------|------|
| type | Enum | Static(0) / Kinematic(1) / Dynamic(2) |

- **来源**: `b2Body.type` / `b2BodyType`
- **物理作用**:
  - **Static**: 质量为零，不受力影响，不移动。用于地面、墙壁。
  - **Kinematic**: 质量为零，速度由用户设置，不受力影响。用于移动平台。
  - **Dynamic**: 有质量，速度由力和约束决定。用于一般物理对象。
- **求解器流程**: 决定是否参与力积分、是否写入速度/位置数据。

---

#### 2.2 `MassData`

| 字段 | 类型 | 说明 |
|------|------|------|
| mass | float | 质量 (kg) |
| inertia | float | 绕质心的转动惯量 (kg*m^2) |
| invMass | float | 质量倒数 (1/kg) |
| invInertia | float | 转动惯量倒数 |

- **来源**: `b2Body.mass, inertia` + `b2BodySim.invMass, invInertia`
- **物理作用**: 牛顿第二定律 `F = ma` 中的 `m`。约束求解器在计算冲量时需要质量倒数。转动惯量决定了力矩对角速度的影响。
- **求解器流程**: 预处理阶段将 invMass/invInertia 写入约束；求解阶段用于冲量计算。

---

#### 2.3 `Damping`

| 字段 | 类型 | 说明 |
|------|------|------|
| linearDamping | float | 线性阻尼系数 |
| angularDamping | float | 角阻尼系数 |

- **来源**: `b2BodySim.linearDamping, angularDamping`
- **物理作用**: 模拟空气阻力/能量耗散。阻尼会在速度积分阶段按比例削减速度：`v *= 1 / (1 + h * damping)`，使物体逐渐减速。
- **求解器流程**: 速度积分阶段读取，应用阻尼因子。

---

#### 2.4 `GravityScale`

| 字段 | 类型 | 说明 |
|------|------|------|
| gravityScale | float | 重力缩放因子（默认 1.0） |

- **来源**: `b2BodySim.gravityScale`
- **物理作用**: 每个物体可独立调整受重力影响的程度。`0.0` 表示无重力（漂浮物），`2.0` 表示双倍重力。
- **求解器流程**: 速度积分阶段：`velocity += h * gravityScale * gravity`。

---

#### 2.5 `ForceAccumulator`

| 字段 | 类型 | 说明 |
|------|------|------|
| force | Vec2 | 累积的外力 (N) |
| torque | float | 累积的外力矩 (N*m) |

- **来源**: `b2BodySim.force, torque`
- **物理作用**: 用户通过 `ApplyForce` / `ApplyTorque` 施加的外力在此累积。速度积分阶段一次性应用所有累积力，然后清零。
- **求解器流程**: 用户阶段写入 -> 速度积分阶段读取并清零。

---

#### 2.6 `SleepState`

| 字段 | 类型 | 说明 |
|------|------|------|
| sleepThreshold | float | 睡眠速度阈值 (m/s) |
| sleepTime | float | 当前累积的低速时间 (s) |
| enableSleep | bool | 是否允许此物体睡眠 |

- **来源**: `b2Body.sleepThreshold, sleepTime, enableSleep`
- **物理作用**: 当物体速度长时间低于阈值时进入睡眠状态，不参与求解，大幅提升性能。唤醒条件：受到碰撞、用户施加力、关联物体唤醒等。
- **求解器流程**: 每步结束后检查岛屿内所有物体的睡眠条件。

---

#### 2.7 `MotionLocks`

| 字段 | 类型 | 说明 |
|------|------|------|
| lockLinearX | bool | 锁定 X 轴平移 |
| lockLinearY | bool | 锁定 Y 轴平移 |
| lockAngularZ | bool | 锁定 Z 轴旋转 |

- **来源**: `b2Body.flags` 中的 `b2_lockLinearX/Y, b2_lockAngularZ`
- **物理作用**: 限制刚体的自由度。例如锁定 Y 轴平移可实现类似横版游戏的物理效果；锁定旋转可防止物体翻转。
- **求解器流程**: 速度积分和约束求解时，沿锁定方向的速度分量被清零。

---

#### 2.8 `BulletFlag`

| 字段 | 类型 | 说明 |
|------|------|------|
| isBullet | bool | 是否为子弹体（启用 CCD） |
| allowFastRotation | bool | 是否允许快速旋转（圆形物体） |

- **来源**: `b2Body.flags` 中的 `b2_isBullet, b2_allowFastRotation`
- **物理作用**: 子弹体启用连续碰撞检测（CCD），防止高速物体穿透其他物体（隧穿效应）。CCD 通过 TOI (Time of Impact) 算法找到精确碰撞时刻。
- **求解器流程**: 步骤结束后，对标记为 bullet 的物体执行额外的 CCD 扫掠检测。

---

#### 2.9 `BodyExtent`

| 字段 | 类型 | 说明 |
|------|------|------|
| minExtent | float | 形状最小范围 |
| maxExtent | float | 形状最大范围 |

- **来源**: `b2BodySim.minExtent, maxExtent`
- **物理作用**: 用于 CCD 的扫掠范围计算。minExtent 决定了高速物体在连续碰撞检测中的最小扫掠距离阈值。
- **求解器流程**: CCD 阶段读取，判断是否需要进行 TOI 检测。

---

### 第 3 类：碰撞形状（Collision Shape）

> 涉及物理阶段：宽相位碰撞检测、窄相位碰撞检测、质量计算

#### 3.1 `CollisionShape`

| 字段 | 类型 | 说明 |
|------|------|------|
| shapeType | Enum | Circle / Capsule / Segment / Polygon / ChainSegment |
| circle | Circle | 圆形：center + radius |
| capsule | Capsule | 胶囊体：center1 + center2 + radius |
| polygon | Polygon | 多边形：vertices[8] + normals[8] + centroid + radius + count |
| segment | Segment | 线段：point1 + point2 |
| chainSegment | ChainSegment | 链段：ghost1 + segment + ghost2 + chainId |

- **来源**: `b2Shape` 中的 union 几何数据
- **物理作用**: 定义了物体的碰撞几何。窄相位碰撞检测函数（如 `b2CollidePolygons`）使用这些几何数据计算接触流形（接触点、法线、穿透深度）。
- **碰撞流程**: 
  1. 宽相位用 AABB 快速筛选可能碰撞的形状对
  2. 窄相位用精确几何计算接触流形
  3. 支持的碰撞对：Circle-Circle, Capsule-Circle, Polygon-Circle, Capsule-Capsule, Polygon-Capsule, Polygon-Polygon, Segment-* 等共 10 种组合

---

#### 3.2 `SurfaceMaterial`

| 字段 | 类型 | 说明 |
|------|------|------|
| friction | float | 库仑（干）摩擦系数，通常 [0,1] |
| restitution | float | 恢复系数（弹性），通常 [0,1] |
| rollingResistance | float | 滚动阻力，通常 [0,1] |
| tangentSpeed | float | 切向速度（传送带效果） |
| userMaterialId | uint64 | 用户自定义材质 ID |

- **来源**: `b2Shape.material` / `b2SurfaceMaterial`
- **物理作用**:
  - **摩擦力**: 约束求解器中的切向冲量计算，防止物体在接触面滑动
  - **恢复系数**: 碰撞后的反弹程度，0=完全非弹性碰撞，1=完全弹性碰撞
  - **滚动阻力**: 抵抗圆形物体滚动的力矩
  - **切向速度**: 使接触面像传送带一样推动物体
- **求解器流程**: 接触预处理阶段混合两个形状的材质参数 -> 约束求解阶段使用混合后的参数。

---

#### 3.3 `ShapeDensity`

| 字段 | 类型 | 说明 |
|------|------|------|
| density | float | 面密度 (kg/m^2) |

- **来源**: `b2Shape.density`
- **物理作用**: 结合几何形状计算质量属性。`质量 = 密度 × 面积`。密度为 0 的形状不贡献质量。
- **计算流程**: 形状创建/修改时 -> 计算 MassData -> 更新刚体的 MassData 组件。

---

#### 3.4 `CollisionFilter`

| 字段 | 类型 | 说明 |
|------|------|------|
| categoryBits | uint64 | 碰撞类别位 |
| maskBits | uint64 | 碰撞掩码位 |
| groupIndex | int | 碰撞组索引 |

- **来源**: `b2Shape.filter` / `b2Filter`
- **物理作用**: 碰撞过滤。两个形状只有在 `(A.mask & B.category) != 0 && (A.category & B.mask) != 0` 时才碰撞。groupIndex 用于强制碰撞/不碰撞。
- **碰撞流程**: 宽相位产出候选对后，先经过滤波器筛选，再进入窄相位。

---

#### 3.5 `ShapeAABB`

| 字段 | 类型 | 说明 |
|------|------|------|
| aabb | AABB | 当前帧的轴对齐包围盒 |
| fatAABB | AABB | 膨胀的 AABB（减少树更新频率） |
| localCentroid | Vec2 | 形状局部质心 |

- **来源**: `b2Shape.aabb, fatAABB, localCentroid`
- **物理作用**: 宽相位碰撞检测的加速结构。当物体移动时，如果新 AABB 仍在 fatAABB 内，则不需要更新动态树。
- **碰撞流程**: 每步开始 -> 计算新 AABB -> 若超出 fatAABB 则更新动态树代理。

---

#### 3.6 `BroadPhaseProxy`

| 字段 | 类型 | 说明 |
|------|------|------|
| proxyKey | int | 动态树中的代理键（包含 bodyType 和 proxyId） |

- **来源**: `b2Shape.proxyKey`
- **物理作用**: 将形状链接到宽相位动态 AABB 树中的节点。代理键编码了物体类型（低2位）和代理ID（高30位），用于快速查询。
- **碰撞流程**: 形状移动时通过 proxyKey 更新动态树 -> 动态树查询返回候选碰撞对。

---

#### 3.7 `ShapeEventFlags`

| 字段 | 类型 | 说明 |
|------|------|------|
| enableSensorEvents | bool | 启用传感器事件 |
| enableContactEvents | bool | 启用接触开始/结束事件 |
| enableHitEvents | bool | 启用碰撞冲击事件 |
| enablePreSolveEvents | bool | 启用预求解事件 |
| enableCustomFiltering | bool | 启用自定义过滤回调 |

- **来源**: `b2Shape` 的事件布尔字段
- **物理作用**: 控制形状产生哪些物理事件。事件系统是 Box2D v3 的重要特性，替代了旧版的回调机制，支持多线程安全。
- **事件流程**: 碰撞检测后 -> 检查标志 -> 生成对应事件到缓冲区 -> 步结束后用户查询事件。

---

#### 3.8 `SensorTag`

| 字段 | 类型 | 说明 |
|------|------|------|
| isSensor | bool | 是否为传感器 |
| sensorIndex | int | 传感器数组中的索引 |

- **来源**: `b2Shape.isSensor` + `b2Shape.sensorIndex`
- **物理作用**: 传感器参与宽相位检测但不产生碰撞响应。用于检测区域（如触发器、范围检测）。传感器在每步结束后通过动态树查询所有重叠形状。
- **传感器流程**: 宽相位检测 -> 传感器重叠查询 -> 生成 BeginTouch/EndTouch 事件。

---

### 第 4 类：关节基础（Joint Base）

> 涉及物理阶段：约束预处理、约束求解（热启动 + 迭代 + 松弛）

#### 4.1 `JointBase`

| 字段 | 类型 | 说明 |
|------|------|------|
| jointType | Enum | Distance/Motor/Prismatic/Revolute/Weld/Wheel/Filter |
| bodyIdA | EntityRef | 关节连接的物体 A |
| bodyIdB | EntityRef | 关节连接的物体 B |
| localFrameA | Transform | 物体 A 上的局部锚点和方向 |
| localFrameB | Transform | 物体 B 上的局部锚点和方向 |
| collideConnected | bool | 连接的物体是否允许相互碰撞 |

- **来源**: `b2JointSim` 的基础字段
- **物理作用**: 定义了关节连接的两个物体及其局部参考坐标。局部锚点相对于物体原点（而非质心），以保持当形状变化时关节不失效。
- **求解器流程**: 预处理阶段将局部锚点转换到世界空间 -> 计算约束雅可比 -> 迭代求解。

---

#### 4.2 `JointConstraintTuning`

| 字段 | 类型 | 说明 |
|------|------|------|
| constraintHertz | float | 约束刚度 (Hz) |
| constraintDampingRatio | float | 约束阻尼比 |
| constraintSoftness | Softness | 预计算的柔性参数 (biasRate, massScale, impulseScale) |

- **来源**: `b2JointSim.constraintHertz, constraintDampingRatio, constraintSoftness`
- **物理作用**: 控制约束的"软硬"程度。`Softness` 结构体中的三个参数用于约束求解器的软约束公式：
  - `biasRate`: 位置纠正偏置率
  - `massScale`: 有效质量缩放（0~1）
  - `impulseScale`: 冲量缩放（0~1，与 massScale 互补，和为 1）
- **求解器流程**: 预处理时根据 hertz 和 dampingRatio 计算 Softness -> 求解时使用。

---

#### 4.3 `JointEventThreshold`

| 字段 | 类型 | 说明 |
|------|------|------|
| forceThreshold | float | 力阈值 (N) |
| torqueThreshold | float | 力矩阈值 (N*m) |

- **来源**: `b2JointSim.forceThreshold, torqueThreshold`
- **物理作用**: 当关节受到的约束力/力矩超过阈值时，生成关节事件。用于检测关节是否承受过大应力（可用于断裂模拟等）。
- **事件流程**: 求解结束后 -> 检查约束力/力矩 -> 超过阈值则写入事件缓冲区。

---

### 第 5 类：特定关节类型（Specific Joint Types）

> 每种关节类型有独立的约束公式和求解逻辑

#### 5.1 `DistanceJointData`

| 字段 | 类型 | 说明 |
|------|------|------|
| length | float | 静止长度 |
| hertz / dampingRatio | float | 弹簧刚度和阻尼 |
| minLength / maxLength | float | 长度限制范围 |
| motorSpeed / maxMotorForce | float | 马达参数 |
| impulse / lowerImpulse / upperImpulse / motorImpulse | float | 暖启动冲量 |
| enableSpring / enableLimit / enableMotor | bool | 功能开关 |

- **来源**: `b2DistanceJoint`
- **物理作用**: 保持两个锚点之间的距离。可配置为：
  - **刚性杆**: 固定距离，无弹簧
  - **弹簧**: 有弹性的连接（弹簧-阻尼器模型）
  - **绳索**: 有最大长度限制
  - **带马达**: 主动改变距离
- **适用场景**: 弹簧、绳索、链条、吊桥

---

#### 5.2 `RevoluteJointData`

| 字段 | 类型 | 说明 |
|------|------|------|
| targetAngle | float | 弹簧目标角度 (rad) |
| hertz / dampingRatio | float | 角弹簧刚度和阻尼 |
| lowerAngle / upperAngle | float | 角度限制 |
| motorSpeed / maxMotorTorque | float | 马达参数 |
| linearImpulse / springImpulse / motorImpulse / lowerImpulse / upperImpulse | float | 暖启动冲量 |
| enableSpring / enableLimit / enableMotor | bool | 功能开关 |

- **来源**: `b2RevoluteJoint`
- **物理作用**: 允许两个物体绕共享点旋转（铰链）。约束消除了锚点处的线性自由度，仅保留旋转自由度。可选角度限制和马达。
- **适用场景**: 门铰链、布娃娃关节、机械臂、链条

---

#### 5.3 `PrismaticJointData`

| 字段 | 类型 | 说明 |
|------|------|------|
| targetTranslation | float | 弹簧目标平移量 |
| hertz / dampingRatio | float | 弹簧刚度和阻尼 |
| lowerTranslation / upperTranslation | float | 平移限制 |
| motorSpeed / maxMotorForce | float | 马达参数 |
| impulse / springImpulse / motorImpulse / lowerImpulse / upperImpulse | float | 暖启动冲量 |
| enableSpring / enableLimit / enableMotor | bool | 功能开关 |

- **来源**: `b2PrismaticJoint`
- **物理作用**: 允许物体 B 沿物体 A 的局部 x 轴滑动，禁止相对旋转（滑块约束）。
- **适用场景**: 活塞、升降平台、滑块机构

---

#### 5.4 `WeldJointData`

| 字段 | 类型 | 说明 |
|------|------|------|
| linearHertz / linearDampingRatio | float | 线性弹簧参数 |
| angularHertz / angularDampingRatio | float | 角弹簧参数 |
| linearImpulse | Vec2 | 线性暖启动冲量 |
| angularImpulse | float | 角暖启动冲量 |

- **来源**: `b2WeldJoint`
- **物理作用**: 将两个物体刚性连接，消除所有相对自由度。可通过弹簧参数使连接具有柔性（模拟软体连接）。
- **适用场景**: 结构体、可破坏连接、软体模拟

---

#### 5.5 `WheelJointData`

| 字段 | 类型 | 说明 |
|------|------|------|
| hertz / dampingRatio | float | 悬挂弹簧参数 |
| lowerTranslation / upperTranslation | float | 悬挂行程限制 |
| motorSpeed / maxMotorTorque | float | 旋转马达参数 |
| perpImpulse / springImpulse / motorImpulse / lowerImpulse / upperImpulse | float | 暖启动冲量 |
| enableSpring / enableLimit / enableMotor | bool | 功能开关 |

- **来源**: `b2WheelJoint`
- **物理作用**: 专为车轮设计。物体 B（车轮）可沿物体 A 的局部轴线做线性运动（悬挂），同时自由旋转。线性弹簧模拟悬挂系统，旋转马达驱动车轮。
- **适用场景**: 车辆悬挂、带弹簧的旋转门

---

#### 5.6 `MotorJointData`

| 字段 | 类型 | 说明 |
|------|------|------|
| linearVelocity | Vec2 | 目标相对线速度 |
| angularVelocity | float | 目标相对角速度 |
| maxVelocityForce / maxVelocityTorque | float | 速度控制的最大力/力矩 |
| linearHertz / linearDampingRatio | float | 位置弹簧参数 |
| angularHertz / angularDampingRatio | float | 角度弹簧参数 |
| maxSpringForce / maxSpringTorque | float | 弹簧最大力/力矩 |
| linearVelocityImpulse / angularVelocityImpulse | float | 速度冲量 |
| linearSpringImpulse / angularSpringImpulse | float | 弹簧冲量 |

- **来源**: `b2MotorJoint`
- **物理作用**: 控制两个物体之间的相对运动。结合了：
  - **速度控制**: 以指定速度驱动相对运动（设为零时产生摩擦效果）
  - **位置弹簧**: 驱动物体回到目标相对位姿
- **适用场景**: 俯视角摩擦、运动控制器、柔性跟随

---

### 第 6 类：接触/碰撞（Contact & Collision）

> 涉及物理阶段：碰撞检测、接触预处理、约束求解、回弹

#### 6.1 `ContactPair`

| 字段 | 类型 | 说明 |
|------|------|------|
| shapeIdA | int | 形状 A 的 ID |
| shapeIdB | int | 形状 B 的 ID |
| bodySimIndexA | int | 物体 A 的仿真数据索引 |
| bodySimIndexB | int | 物体 B 的仿真数据索引 |
| flags | uint32 | 接触状态标志 |

- **来源**: `b2ContactSim` 的标识字段
- **物理作用**: 标识一对碰撞中的形状。当两个形状的 AABB 在宽相位重叠时创建，AABB 不再重叠时销毁。
- **碰撞流程**: 宽相位产出候选对 -> 创建 ContactPair -> 每步更新窄相位碰撞。

---

#### 6.2 `ContactManifold`

| 字段 | 类型 | 说明 |
|------|------|------|
| normal | Vec2 | 接触法线（A -> B） |
| pointCount | int | 接触点数量 (0, 1, 或 2) |
| points[2].point | Vec2 | 世界空间接触点 |
| points[2].anchorA / anchorB | Vec2 | 相对于物体质心的锚点 |
| points[2].separation | float | 穿透深度（负值表示穿透） |
| points[2].normalImpulse | float | 法向冲量（约束力） |
| points[2].tangentImpulse | float | 切向冲量（摩擦力） |
| points[2].totalNormalImpulse | float | 总法向冲量（含暖启动） |
| points[2].normalVelocity | float | 预求解时的相对法向速度 |
| rollingImpulse | float | 滚动阻力冲量 |

- **来源**: `b2ContactSim.manifold` / `b2Manifold`
- **物理作用**: 碰撞约束的核心数据。每个接触点产生一个法向约束（防止穿透）和一个切向约束（摩擦）。
  - **法向冲量**: 推开重叠的物体
  - **切向冲量**: 限制接触面的相对滑动
  - **暖启动**: 使用上一帧的冲量值初始化本帧，极大加速收敛
- **求解器流程**: 碰撞检测写入 -> 预处理计算锚点和有效质量 -> 暖启动 -> 迭代求解 -> 回弹处理 -> 存储冲量。

---

#### 6.3 `ContactMaterial`

| 字段 | 类型 | 说明 |
|------|------|------|
| friction | float | 混合后的摩擦系数 |
| restitution | float | 混合后的恢复系数 |
| rollingResistance | float | 混合后的滚动阻力 |
| tangentSpeed | float | 接触切向速度（传送带） |

- **来源**: `b2ContactSim.friction, restitution, rollingResistance, tangentSpeed`
- **物理作用**: 两个碰撞形状的材质属性混合结果。默认混合规则：
  - **摩擦**: `sqrt(frictionA * frictionB)`
  - **恢复系数**: `max(restitutionA, restitutionB)`
- **求解器流程**: 接触创建/更新时混合 -> 约束求解时使用。

---

#### 6.4 `ContactCache`

| 字段 | 类型 | 说明 |
|------|------|------|
| count | uint16 | 缓存的单纯形顶点数 |
| indexA[3] | uint8 | 形状 A 上的顶点索引 |
| indexB[3] | uint8 | 形状 B 上的顶点索引 |

- **来源**: `b2ContactSim.cache` / `b2SimplexCache`
- **物理作用**: GJK (Gilbert-Johnson-Keerthi) 距离算法的暖启动缓存。当连续帧中两个形状变化较小时，缓存上一帧的单纯形可大幅减少 GJK 迭代次数。
- **碰撞流程**: 窄相位碰撞检测读取缓存 -> 执行 GJK/EPA -> 更新缓存。

---

### 第 7 类：岛屿与求解器（Island & Solver）

> 涉及物理阶段：岛屿构建、睡眠判定、并行求解

#### 7.1 `IslandMembership`

| 字段 | 类型 | 说明 |
|------|------|------|
| islandId | int | 所属岛屿 ID |
| islandPrev | int | 岛屿双向链表前驱 |
| islandNext | int | 岛屿双向链表后继 |

- **来源**: `b2Body.islandId, islandPrev, islandNext`
- **物理作用**: 岛屿是图论中的连通分量。通过接触和关节连接的物体属于同一个岛屿。岛屿的主要作用：
  1. **睡眠**: 整个岛屿内所有物体都低速时，整个岛屿进入睡眠
  2. **并行求解**: 不同岛屿之间无依赖，可并行求解
  3. **岛屿分裂**: 当接触/关节断开时，需要检查岛屿是否需要分裂
- **求解器流程**: 接触开始/结束时合并/分裂岛屿 -> 求解前按岛屿分组 -> 睡眠检查。

---

### 第 8 类：传感器（Sensor）

> 涉及物理阶段：传感器重叠检测

#### 8.1 `SensorOverlaps`

| 字段 | 类型 | 说明 |
|------|------|------|
| overlaps | Array<Visitor> | 当前重叠的形状列表 |
| hits | Array<Visitor> | CCD 检测到的传感器命中 |

- **来源**: `b2Sensor.overlaps1/overlaps2, hits`
- **物理作用**: 传感器在每步结束后查询动态树，找到所有与之重叠的形状。使用双缓冲（overlaps1/overlaps2）比较前后帧差异，生成 BeginTouch/EndTouch 事件。
- **传感器流程**: 步结束 -> 查询动态树 -> 与上一帧对比 -> 生成事件。

---

## 四、物理计算流水线中各 Component 的参与关系

下图展示了 `b2World_Step()` 的主要阶段以及每个阶段读写的 Component：

```
┌─────────────────────────────────────────────────────────────────┐
│                    b2World_Step() 主流程                         │
├─────────────────────────────────────────────────────────────────┤
│                                                                 │
│  1. 宽相位碰撞检测 (Broad Phase)                                 │
│     读取: ShapeAABB, BroadPhaseProxy, CollisionFilter            │
│     写入: ContactPair (新建/销毁)                                │
│                                                                 │
│  2. 窄相位碰撞检测 (Collide)                                    │
│     读取: CollisionShape, PhysicsTransform, CenterOfMass,        │
│           CollisionFilter, ContactCache                          │
│     写入: ContactManifold, ContactMaterial, ContactCache         │
│                                                                 │
│  3. 岛屿管理 (Island Merge/Split)                               │
│     读取/写入: IslandMembership                                  │
│                                                                 │
│  ┌───────────── 子步循环 (Sub-step Loop) ──────────────┐       │
│  │                                                      │       │
│  │  4. 约束预处理 (Prepare Joints & Contacts)           │       │
│  │     读取: JointBase, JointConstraintTuning,           │       │
│  │           所有 Joint*Data, ContactManifold,            │       │
│  │           MassData, PhysicsTransform, CenterOfMass    │       │
│  │     写入: 约束内部中间数据                             │       │
│  │                                                      │       │
│  │  5. 速度积分 (Integrate Velocities)                   │       │
│  │     读取: ForceAccumulator, GravityScale, Damping,    │       │
│  │           MassData, MotionLocks                        │       │
│  │     写入: PhysicsVelocity                             │       │
│  │                                                      │       │
│  │  6. 暖启动 (Warm Start)                               │       │
│  │     读取: ContactManifold (上帧冲量), Joint冲量        │       │
│  │     写入: PhysicsVelocity                             │       │
│  │                                                      │       │
│  │  7. 约束求解 (Solve Impulses)                         │       │
│  │     读取: ContactManifold, ContactMaterial,            │       │
│  │           所有 Joint*Data, PhysicsVelocity, MassData  │       │
│  │     写入: PhysicsVelocity, 冲量累积                   │       │
│  │                                                      │       │
│  │  8. 位置积分 (Integrate Positions)                    │       │
│  │     读取: PhysicsVelocity                             │       │
│  │     写入: DeltaTransform                              │       │
│  │                                                      │       │
│  │  9. 松弛求解 (Relax Impulses)                         │       │
│  │     读取/写入: 同约束求解，但不使用位置偏置            │       │
│  │                                                      │       │
│  │  10. 回弹处理 (Apply Restitution)                     │       │
│  │      读取: ContactMaterial.restitution,               │       │
│  │            ContactManifold.normalVelocity             │       │
│  │      写入: PhysicsVelocity                            │       │
│  │                                                      │       │
│  │  11. 存储冲量 (Store Impulses)                        │       │
│  │      写入: ContactManifold (用于下帧暖启动)            │       │
│  │                                                      │       │
│  └──────────────────────────────────────────────────────┘       │
│                                                                 │
│  12. 应用变换 (Finalize Positions)                               │
│      读取: DeltaTransform, CenterOfMass                          │
│      写入: PhysicsTransform, CenterOfMass                        │
│                                                                 │
│  13. 连续碰撞检测 (CCD / Bullets)                               │
│      读取: BulletFlag, BodyExtent, CollisionShape,               │
│            PhysicsTransform, CenterOfMass                        │
│      写入: PhysicsTransform (回退到 TOI 时刻)                    │
│                                                                 │
│  14. 宽相位更新 (Refit BVH)                                     │
│      读取: PhysicsTransform, CollisionShape                      │
│      写入: ShapeAABB, BroadPhaseProxy                            │
│                                                                 │
│  15. 传感器检测 (Sensor Overlap)                                 │
│      读取: SensorTag, ShapeAABB                                  │
│      写入: SensorOverlaps                                        │
│                                                                 │
│  16. 睡眠岛屿 (Sleep Islands)                                   │
│      读取: SleepState, IslandMembership, PhysicsVelocity         │
│      写入: SleepState                                            │
│                                                                 │
│  17. 生成事件 (Events)                                           │
│      读取: ShapeEventFlags, JointEventThreshold                  │
│      写入: 事件缓冲区（Body/Contact/Sensor/Joint Events）        │
│                                                                 │
└─────────────────────────────────────────────────────────────────┘
```

---

## 五、ECS System（系统）建议

基于以上组件，物理 ECS 架构可设计以下 System：

| System | 读取的 Component | 写入的 Component |
|--------|-----------------|-----------------|
| BroadPhaseSystem | ShapeAABB, BroadPhaseProxy, CollisionFilter | ContactPair |
| NarrowPhaseSystem | CollisionShape, PhysicsTransform, CenterOfMass, ContactCache | ContactManifold, ContactMaterial, ContactCache |
| IslandSystem | IslandMembership, ContactPair | IslandMembership |
| VelocityIntegrationSystem | ForceAccumulator, GravityScale, Damping, MassData, MotionLocks | PhysicsVelocity |
| ConstraintPrepareSystem | JointBase, 所有 Joint*Data, MassData, PhysicsTransform | 约束中间数据 |
| WarmStartSystem | ContactManifold, Joint*Data | PhysicsVelocity |
| ConstraintSolveSystem | ContactManifold, ContactMaterial, Joint*Data, MassData | PhysicsVelocity |
| PositionIntegrationSystem | PhysicsVelocity | DeltaTransform |
| RestitutionSystem | ContactMaterial, ContactManifold | PhysicsVelocity |
| TransformFinalizeSystem | DeltaTransform, CenterOfMass | PhysicsTransform |
| CCDSystem | BulletFlag, BodyExtent, CollisionShape, CenterOfMass | PhysicsTransform |
| BVHRefitSystem | PhysicsTransform, CollisionShape | ShapeAABB, BroadPhaseProxy |
| SensorSystem | SensorTag, ShapeAABB | SensorOverlaps |
| SleepSystem | SleepState, IslandMembership, PhysicsVelocity | SleepState |
| EventSystem | ShapeEventFlags, JointEventThreshold | 事件缓冲区 |

---

## 六、总结

将 Box2D v3 转换为 ECS 架构共拆分出 **36 个 Component**，分为 8 大类。这些组件覆盖了 2D 刚体物理模拟的全部核心需求：

- **4 个变换/位置组件** — 物体在世界中的位姿和运动状态
- **9 个物理属性组件** — 质量、阻尼、重力、睡眠等固有属性
- **8 个碰撞形状组件** — 几何体、材质、碰撞过滤、AABB 等
- **3 个关节基础组件** — 关节的通用连接和调参数据
- **6 个特定关节组件** — 距离、旋转、滑动、焊接、车轮、马达
- **4 个接触/碰撞组件** — 接触流形、材质混合、GJK 缓存
- **1 个岛屿组件** — 连通性和睡眠管理
- **1 个传感器组件** — 重叠检测事件

> **注意**: Box2D v3 内部已经大量使用 DOD 设计（SoA 布局、连续数组、约束图着色并行），转换为 ECS 时可以复用其数据布局思想，重点是将耦合的结构体拆分为独立的 Component，并通过 System 的查询（Query/Archetype）来组织计算流程。
