# PhysicsFieldMetaRegistration

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 物理 SoA 组件的 FieldMeta 手动注册。 在 SubsystemRegistration 阶段运行, 早于 EcsWorld 创建和 Archetype 构建。 注册 Body 4 热路径组件 ([PhysTransform](PhysTransform.md) / [PhysMotion](PhysMotion.md) / [PhysMassProps](PhysMassProps.md) / [PhysForceAccum](PhysForceAccum.md)) 的字段数量、字段大小和结构体内字段偏移。 [PhysBodyState](PhysBodyState.md) 不注册 (AoS, 混合类型低频读, FieldCounts = 0)。 Geo 组件不注册 (AoS, per-type 固定大小, NarrowPhase 读整结构体)。
- 源码位置:
  - [Components/PhysicsFieldMetaRegistration.cs:26](../Components/PhysicsFieldMetaRegistration.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Register](#register) | 无 | 无 | 无 |

### 内部引用

[PhysBodyState](PhysBodyState.md), [PhysForceAccum](PhysForceAccum.md), [PhysMassProps](PhysMassProps.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md)

## Register

- 签名:

```csharp
static void Register()
```

- 源码位置: [Components/PhysicsFieldMetaRegistration.cs:27](../Components/PhysicsFieldMetaRegistration.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 执行 `int bi;`.
2. 更新 `bi`.
3. 更新 `FieldMeta.FieldCounts[bi]`.
4. 更新 `FieldMeta.FieldSizes[bi]`.
5. 更新 `FieldMeta.FieldOffsetsInStruct[bi]`.
6. 更新 `bi`.
7. 更新 `FieldMeta.FieldCounts[bi]`.
8. 更新 `FieldMeta.FieldSizes[bi]`.
9. 更新 `FieldMeta.FieldOffsetsInStruct[bi]`.
10. 更新 `bi`.
11. 更新 `FieldMeta.FieldCounts[bi]`.
12. 更新 `FieldMeta.FieldSizes[bi]`.
13. 更新 `FieldMeta.FieldOffsetsInStruct[bi]`.
14. 更新 `bi`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[PhysForceAccum](PhysForceAccum.md), [PhysMassProps](PhysMassProps.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md)
