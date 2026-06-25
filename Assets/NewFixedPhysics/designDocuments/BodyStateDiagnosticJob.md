# BodyStateDiagnosticJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 值类型数据结构，通常用于 Burst/Job/ECS 热路径数据传递。
- 源码位置:
  - [Systems/PhysicsSystemGroup.cs:619](../Systems/PhysicsSystemGroup.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyStates` | [BodyStateSoA](BodyStateSoA.md) | 数据成员，供类型方法读取或更新。 |
| `BodySims` | [BodySimSoA](BodySimSoA.md) | 数据成员，供类型方法读取或更新。 |
| `Diagnostics` | [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `Stage` | int | 数据成员，供类型方法读取或更新。 |
| `SubStep` | int | 数据成员，供类型方法读取或更新。 |
| `MaxVelocityAbsRaw` | long | 数据成员，供类型方法读取或更新。 |
| `MaxAngularVelocityAbsRaw` | long | 数据成员，供类型方法读取或更新。 |
| `MaxDeltaPositionAbsRaw` | long | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `index` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [BodyStateSoA](BodyStateSoA.md)

## Execute

- 签名:

```csharp
public void Execute(int index)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:629](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int simIndex`.
2. 调用 `BodyStateDiagnosticRecorder.RecordIfSuspicious(...)`.
3. 执行 `Diagnostics,`.
4. 执行 `Stage,`.
5. 执行 `SubStep,`.
6. 执行 `-1,`.
7. 执行 `index,`.
8. 执行 `BodySims.SimToEntity[simIndex],`.
9. 执行 `simIndex,`.
10. 执行 `BodyStates,`.
11. 执行 `BodySims,`.
12. 执行 `MaxVelocityAbsRaw,`.
13. 执行 `MaxAngularVelocityAbsRaw,`.
14. 执行 `MaxDeltaPositionAbsRaw);`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateDiagnosticRecorder](BodyStateDiagnosticRecorder.md)
