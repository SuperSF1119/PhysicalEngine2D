# IslandSim

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Awake [Island](Island.md) 引用条目。存储在 [IslandStore](IslandStore.md).AwakeIslands 列表中。 M03B GatherSystem 遍历此列表确定 per-island SoA 分段; M06 [SleepIslandSystem](SleepIslandSystem.md) 遍历此列表判定休眠。
- 源码位置:
  - [Stores/IslandStore.cs:174](../Stores/IslandStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `IslandId` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [IslandSim](#islandsim) | `islandId` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[Island](Island.md), [IslandStore](IslandStore.md), [SleepIslandSystem](SleepIslandSystem.md)

## IslandSim

[Island](Island.md) 的全局唯一 ID (= SideStoreBlock 的 slot index)。 通过 [IslandStore](IslandStore.md).GetIsland(IslandId) 访问 [Island](Island.md) 结构体。

- 签名:

```csharp
public IslandSim(int islandId) => IslandId = islandId;
```

- 源码位置: [Stores/IslandStore.cs:179](../Stores/IslandStore.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
