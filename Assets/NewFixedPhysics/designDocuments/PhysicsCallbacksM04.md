# PhysicsCallbacksM04

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: M04 回调注册工具。提供 PreSolve + CustomFilter 回调的设置/清除方法。 回调仅在 Step 外注册/清除。Step 期间 [PhysicsWorld](PhysicsWorld.md).IsLocked 为 true 时禁止修改。
- 源码位置:
  - [Events/PreSolveCallback.cs:52](../Events/PreSolveCallback.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [SetPreSolveCallback](#setpresolvecallback) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SetPreSolveCallback](#setpresolvecallback) | `callback` | FunctionPointer<PreSolveDelegate> | 回调、委托或函数指针参数。 |
| [ClearPreSolveCallback](#clearpresolvecallback) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SetCustomFilterCallback](#setcustomfiltercallback) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SetCustomFilterCallback](#setcustomfiltercallback) | `callback` | FunctionPointer<CustomFilterDelegate> | 回调、委托或函数指针参数。 |
| [ClearCustomFilterCallback](#clearcustomfiltercallback) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 内部引用

[PhysicsWorld](PhysicsWorld.md)

## SetPreSolveCallback

- 签名:

```csharp
public static void SetPreSolveCallback( ref PhysicsWorld world, FunctionPointer<PreSolveDelegate> callback)
```

- 源码位置: [Events/PreSolveCallback.cs:53](../Events/PreSolveCallback.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `callback` | FunctionPointer<PreSolveDelegate> | 回调、委托或函数指针参数。 |

### 伪代码

1. 更新 `world.PreSolveCallback`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)

## ClearPreSolveCallback

- 签名:

```csharp
public static void ClearPreSolveCallback(ref PhysicsWorld world)
```

- 源码位置: [Events/PreSolveCallback.cs:71](../Events/PreSolveCallback.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `world.PreSolveCallback`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)

## SetCustomFilterCallback

- 签名:

```csharp
public static void SetCustomFilterCallback( ref PhysicsWorld world, FunctionPointer<CustomFilterDelegate> callback)
```

- 源码位置: [Events/PreSolveCallback.cs:81](../Events/PreSolveCallback.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `callback` | FunctionPointer<CustomFilterDelegate> | 回调、委托或函数指针参数。 |

### 伪代码

1. 更新 `world.CustomFilterCallback`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)

## ClearCustomFilterCallback

- 签名:

```csharp
public static void ClearCustomFilterCallback(ref PhysicsWorld world)
```

- 源码位置: [Events/PreSolveCallback.cs:101](../Events/PreSolveCallback.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `world.CustomFilterCallback`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)
