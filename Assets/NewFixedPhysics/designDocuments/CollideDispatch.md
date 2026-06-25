# CollideDispatch

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 碰撞分发表的初始化和分发 API。 CreateTable: 编译 24 个 Burst 函数指针, 返回 blittable [CollideDispatchTable](CollideDispatchTable.md)。 Collide / CollideFromBuffer: 分发碰撞检测, 自动排序 + [Manifold](Manifold.md) 翻转。
- 源码位置:
  - [Collision/CollideDispatch.cs:166](../Collision/CollideDispatch.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `N` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [CreateTable](#createtable) | 无 | 无 | 无 |
| [Collide](#collide) | `table` | [CollideDispatchTable](CollideDispatchTable.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [Collide](#collide) | `typeA` | [ShapeType](ShapeType.md) | 调用方传入的业务参数。 |
| [Collide](#collide) | `typeB` | [ShapeType](ShapeType.md) | 调用方传入的业务参数。 |
| [Collide](#collide) | `shapeA` | [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Collide](#collide) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Collide](#collide) | `shapeB` | [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Collide](#collide) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Collide](#collide) | `cache` | [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CollideFromBuffer](#collidefrombuffer) | `table` | [CollideDispatchTable](CollideDispatchTable.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CollideFromBuffer](#collidefrombuffer) | `typeA` | byte | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `typeB` | byte | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `geoA` | byte* | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `posXA` | long | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `posYA` | long | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `rotCA` | long | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `rotSA` | long | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `geoB` | byte* | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `posXB` | long | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `posYB` | long | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `rotCB` | long | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `rotSB` | long | 调用方传入的业务参数。 |
| [CollideFromBuffer](#collidefrombuffer) | `cache` | [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [TransformFromRaw](#transformfromraw) | `posX` | long | 调用方传入的业务参数。 |
| [TransformFromRaw](#transformfromraw) | `posY` | long | 调用方传入的业务参数。 |
| [TransformFromRaw](#transformfromraw) | `rotC` | long | 调用方传入的业务参数。 |
| [TransformFromRaw](#transformfromraw) | `rotS` | long | 调用方传入的业务参数。 |
| [FlipManifold](#flipmanifold) | `m` | [Manifold](Manifold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeProxyFromBuffer](#makeproxyfrombuffer) | `shapeType` | byte | 调用方传入的业务参数。 |
| [MakeProxyFromBuffer](#makeproxyfrombuffer) | `geoData` | byte* | 调用方传入的业务参数。 |
| [WrapCC](#wrapcc) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapCC](#wrapcc) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapCC](#wrapcc) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapCC](#wrapcc) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapCC](#wrapcc) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapCC](#wrapcc) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [WrapCpC](#wrapcpc) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapCpC](#wrapcpc) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapCpC](#wrapcpc) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapCpC](#wrapcpc) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapCpC](#wrapcpc) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapCpC](#wrapcpc) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [WrapCpCp](#wrapcpcp) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapCpCp](#wrapcpcp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapCpCp](#wrapcpcp) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapCpCp](#wrapcpcp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapCpCp](#wrapcpcp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapCpCp](#wrapcpcp) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [WrapSC](#wrapsc) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapSC](#wrapsc) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapSC](#wrapsc) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapSC](#wrapsc) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapSC](#wrapsc) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapSC](#wrapsc) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [WrapSCp](#wrapscp) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapSCp](#wrapscp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapSCp](#wrapscp) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapSCp](#wrapscp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapSCp](#wrapscp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapSCp](#wrapscp) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [WrapPC](#wrappc) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapPC](#wrappc) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapPC](#wrappc) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapPC](#wrappc) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapPC](#wrappc) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapPC](#wrappc) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [WrapPCp](#wrappcp) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapPCp](#wrappcp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapPCp](#wrappcp) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapPCp](#wrappcp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapPCp](#wrappcp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapPCp](#wrappcp) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [WrapSP](#wrapsp) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapSP](#wrapsp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapSP](#wrapsp) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapSP](#wrapsp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapSP](#wrapsp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapSP](#wrapsp) | `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [WrapPP](#wrappp) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapPP](#wrappp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapPP](#wrappp) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapPP](#wrappp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapPP](#wrappp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapPP](#wrappp) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [WrapChC](#wrapchc) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapChC](#wrapchc) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapChC](#wrapchc) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapChC](#wrapchc) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapChC](#wrapchc) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapChC](#wrapchc) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [WrapChCp](#wrapchcp) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapChCp](#wrapchcp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapChCp](#wrapchcp) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapChCp](#wrapchcp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapChCp](#wrapchcp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapChCp](#wrapchcp) | `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [WrapChP](#wrapchp) | `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapChP](#wrapchp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapChP](#wrapchp) | `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| [WrapChP](#wrapchp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [WrapChP](#wrapchp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [WrapChP](#wrapchp) | `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufCC](#bufcc) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufCC](#bufcc) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufCC](#bufcc) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufCC](#bufcc) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufCC](#bufcc) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufCC](#bufcc) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufCpC](#bufcpc) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufCpC](#bufcpc) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufCpC](#bufcpc) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufCpC](#bufcpc) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufCpC](#bufcpc) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufCpC](#bufcpc) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufCpCp](#bufcpcp) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufCpCp](#bufcpcp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufCpCp](#bufcpcp) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufCpCp](#bufcpcp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufCpCp](#bufcpcp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufCpCp](#bufcpcp) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufSC](#bufsc) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufSC](#bufsc) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufSC](#bufsc) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufSC](#bufsc) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufSC](#bufsc) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufSC](#bufsc) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufSCp](#bufscp) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufSCp](#bufscp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufSCp](#bufscp) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufSCp](#bufscp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufSCp](#bufscp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufSCp](#bufscp) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufPC](#bufpc) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufPC](#bufpc) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufPC](#bufpc) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufPC](#bufpc) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufPC](#bufpc) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufPC](#bufpc) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufPCp](#bufpcp) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufPCp](#bufpcp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufPCp](#bufpcp) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufPCp](#bufpcp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufPCp](#bufpcp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufPCp](#bufpcp) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufSP](#bufsp) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufSP](#bufsp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufSP](#bufsp) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufSP](#bufsp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufSP](#bufsp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufSP](#bufsp) | `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufPP](#bufpp) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufPP](#bufpp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufPP](#bufpp) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufPP](#bufpp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufPP](#bufpp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufPP](#bufpp) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufChC](#bufchc) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufChC](#bufchc) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufChC](#bufchc) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufChC](#bufchc) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufChC](#bufchc) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufChC](#bufchc) | `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufChCp](#bufchcp) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufChCp](#bufchcp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufChCp](#bufchcp) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufChCp](#bufchcp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufChCp](#bufchcp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufChCp](#bufchcp) | `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |
| [BufChP](#bufchp) | `geoA` | byte* | 调用方传入的业务参数。 |
| [BufChP](#bufchp) | `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufChP](#bufchp) | `geoB` | byte* | 调用方传入的业务参数。 |
| [BufChP](#bufchp) | `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| [BufChP](#bufchp) | `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| [BufChP](#bufchp) | `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 内部引用

[Capsule](Capsule.md), [ChainSegment](ChainSegment.md), [Circle](Circle.md), [CollideDispatchTable](CollideDispatchTable.md), [DistanceCache](DistanceCache.md), [DistanceProxy](DistanceProxy.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Segment](Segment.md), [ShapeType](ShapeType.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## CreateTable

- 签名:

```csharp
public static CollideDispatchTable CreateTable()
```

- 源码位置: [Collision/CollideDispatch.cs:169](../Collision/CollideDispatch.cs)
- 返回值: `[CollideDispatchTable](CollideDispatchTable.md)`

### 入参

无

### 伪代码

1. 更新 `var t`.
2. 调用 `t.SetTable(...)`.
3. 调用 `t.SetTable(...)`.
4. 调用 `t.SetTable(...)`.
5. 调用 `t.SetTable(...)`.
6. 调用 `t.SetTable(...)`.
7. 调用 `t.SetTable(...)`.
8. 调用 `t.SetTable(...)`.
9. 调用 `t.SetTable(...)`.
10. 调用 `t.SetTable(...)`.
11. 调用 `t.SetTable(...)`.
12. 调用 `t.SetTable(...)`.
13. 调用 `t.SetTable(...)`.
14. 调用 `t.SetBufferTable(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CollideDispatchTable](CollideDispatchTable.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md), [UnionShape](UnionShape.md)

## Collide

- 签名:

```csharp
public static Manifold Collide( ref CollideDispatchTable table, ShapeType typeA, ShapeType typeB, in UnionShape shapeA, in Transform xfA, in UnionShape shapeB, in Transform xfB, ref DistanceCache cache)
```

- 源码位置: [Collision/CollideDispatch.cs:216](../Collision/CollideDispatch.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `table` | ref [CollideDispatchTable](CollideDispatchTable.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `typeA` | [ShapeType](ShapeType.md) | 调用方传入的业务参数。 |
| `typeB` | [ShapeType](ShapeType.md) | 调用方传入的业务参数。 |
| `shapeA` | in [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `shapeB` | in [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `cache` | ref [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `bool swapped`.
2. 如果满足 `swapped`，进入条件分支。
3. 更新 `int idx`.
4. 更新 `var manifold`.
5. 返回 `FlipManifold(manifold)`.
6. 执行 `else`.
7. 更新 `int idx`.
8. 返回 `table.InvokeTable(idx, shapeA, xfA, shapeB, xfB, ref cache)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CollideDispatchTable](CollideDispatchTable.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ShapeType](ShapeType.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## CollideFromBuffer

- 签名:

```csharp
public static Manifold CollideFromBuffer( ref CollideDispatchTable table, byte typeA, byte typeB, byte* geoA, long posXA, long posYA, long rotCA, long rotSA, byte* geoB, long posXB, long posYB, long rotCB, long rotSB, ref DistanceCache cache)
```

- 源码位置: [Collision/CollideDispatch.cs:248](../Collision/CollideDispatch.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `table` | ref [CollideDispatchTable](CollideDispatchTable.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `typeA` | byte | 调用方传入的业务参数。 |
| `typeB` | byte | 调用方传入的业务参数。 |
| `geoA` | byte* | 调用方传入的业务参数。 |
| `posXA` | long | 调用方传入的业务参数。 |
| `posYA` | long | 调用方传入的业务参数。 |
| `rotCA` | long | 调用方传入的业务参数。 |
| `rotSA` | long | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `posXB` | long | 调用方传入的业务参数。 |
| `posYB` | long | 调用方传入的业务参数。 |
| `rotCB` | long | 调用方传入的业务参数。 |
| `rotSB` | long | 调用方传入的业务参数。 |
| `cache` | ref [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `var xfA`.
2. 更新 `var xfB`.
3. 更新 `bool swapped`.
4. 如果满足 `swapped`，进入条件分支。
5. 更新 `var tmpType`.
6. 更新 `var tmpGeo`.
7. 更新 `var tmpXf`.
8. 更新 `int idx`.
9. 更新 `var manifold`.
10. 如果满足 `swapped`，进入条件分支。
11. 更新 `manifold`.
12. 返回 `manifold`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CollideDispatchTable](CollideDispatchTable.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md)

## TransformFromRaw

- 签名:

```csharp
private static Transform TransformFromRaw(long posX, long posY, long rotC, long rotS)
```

- 源码位置: [Collision/CollideDispatch.cs:287](../Collision/CollideDispatch.cs)
- 返回值: `[Transform](Transform.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `posX` | long | 调用方传入的业务参数。 |
| `posY` | long | 调用方传入的业务参数。 |
| `rotC` | long | 调用方传入的业务参数。 |
| `rotS` | long | 调用方传入的业务参数。 |

### 伪代码

1. 执行 `Transform xf;`.
2. 更新 `xf.P`.
3. 更新 `xf.Q`.
4. 返回 `xf`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md), [Transform](Transform.md)

## FlipManifold

- 签名:

```csharp
internal static Manifold FlipManifold(in Manifold m)
```

- 源码位置: [Collision/CollideDispatch.cs:304](../Collision/CollideDispatch.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `m` | in [Manifold](Manifold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Manifold flipped`.
2. 更新 `flipped.Normal`.
3. 如果满足 `m.PointCount >= 1`，进入条件分支。
4. 更新 `flipped.Point1.AnchorA`.
5. 更新 `flipped.Point1.AnchorB`.
6. 如果满足 `m.PointCount >= 2`，进入条件分支。
7. 更新 `flipped.Point2.AnchorA`.
8. 更新 `flipped.Point2.AnchorB`.
9. 返回 `flipped`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [Manifold](Manifold.md)

## MakeProxyFromBuffer

- 签名:

```csharp
public static DistanceProxy MakeProxyFromBuffer(byte shapeType, byte* geoData)
```

- 源码位置: [Collision/CollideDispatch.cs:329](../Collision/CollideDispatch.cs)
- 返回值: `[DistanceProxy](DistanceProxy.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shapeType` | byte | 调用方传入的业务参数。 |
| `geoData` | byte* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `long* longs`.
2. 调用 `switch(...)`.
3. 调用 `case(...)`.
4. 更新 `FVector2 center`.
5. 更新 `FP radius`.
6. 返回 `DistanceFunc.MakeProxy(center, radius)`.
7. 调用 `case(...)`.
8. 更新 `FVector2 c1`.
9. 更新 `FVector2 c2`.
10. 更新 `FP radius`.
11. 更新 `FixedArray8<FVector2> verts`.
12. 更新 `verts[0]`.
13. 更新 `verts[1]`.
14. 返回 `DistanceFunc.MakeProxy(in verts, 2, radius)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Capsule](Capsule.md), [ChainSegment](ChainSegment.md), [Circle](Circle.md), [DistanceFunc](DistanceFunc.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md), [PhysicsConstants](PhysicsConstants.md), [Polygon](Polygon.md), [Segment](Segment.md), [ShapeType](ShapeType.md)

## WrapCC

- 签名:

```csharp
private static void WrapCC( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideCircles((*a).Circle, *xfA, (*b).Circle, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:409](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Circle](Circle.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## WrapCpC

- 签名:

```csharp
private static void WrapCpC( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideCapsuleAndCircle((*a).Capsule, *xfA, (*b).Circle, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:426](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Capsule](Capsule.md), [Circle](Circle.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## WrapCpCp

- 签名:

```csharp
private static void WrapCpCp( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideCapsules((*a).Capsule, *xfA, (*b).Capsule, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:434](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Capsule](Capsule.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## WrapSC

- 签名:

```csharp
private static void WrapSC( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideSegmentAndCircle((*a).Segment, *xfA, (*b).Circle, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:442](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Circle](Circle.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Segment](Segment.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## WrapSCp

- 签名:

```csharp
private static void WrapSCp( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideSegmentAndCapsule((*a).Segment, *xfA, (*b).Capsule, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:450](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Capsule](Capsule.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Segment](Segment.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## WrapPC

- 签名:

```csharp
private static void WrapPC( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollidePolygonAndCircle((*a).Polygon, *xfA, (*b).Circle, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:458](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Circle](Circle.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## WrapPCp

- 签名:

```csharp
private static void WrapPCp( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollidePolygonAndCapsule((*a).Polygon, *xfA, (*b).Capsule, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:466](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Capsule](Capsule.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## WrapSP

- 签名:

```csharp
private static void WrapSP( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold)
```

- 源码位置: [Collision/CollideDispatch.cs:474](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var m`.
2. 更新 `*manifold`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Segment](Segment.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## WrapPP

- 签名:

```csharp
private static void WrapPP( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollidePolygons((*a).Polygon, *xfA, (*b).Polygon, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:488](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## WrapChC

- 签名:

```csharp
private static void WrapChC( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideChainSegmentAndCircle((*a).ChainSegment, *xfA, (*b).Circle, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:496](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[ChainSegment](ChainSegment.md), [Circle](Circle.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## WrapChCp

- 签名:

```csharp
private static void WrapChCp( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold)
```

- 源码位置: [Collision/CollideDispatch.cs:504](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `DistanceCache localCache`.
2. 更新 `*manifold`.
3. 执行 `(*a).ChainSegment, *xfA, (*b).Capsule, *xfB, ref localCache);`.
4. 更新 `*cache`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Capsule](Capsule.md), [ChainSegment](ChainSegment.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## WrapChP

- 签名:

```csharp
private static void WrapChP( UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB, DistanceCache* cache, Manifold* manifold)
```

- 源码位置: [Collision/CollideDispatch.cs:517](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `b` | [UnionShape](UnionShape.md)* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `DistanceCache localCache`.
2. 更新 `*manifold`.
3. 执行 `(*a).ChainSegment, *xfA, (*b).Polygon, *xfB, ref localCache);`.
4. 更新 `*cache`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ChainSegment](ChainSegment.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## BufCC

- 签名:

```csharp
private static void BufCC( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideCircles(*(Circle*)geoA, *xfA, *(Circle*)geoB, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:530](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Circle](Circle.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Transform](Transform.md)

## BufCpC

- 签名:

```csharp
private static void BufCpC( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideCapsuleAndCircle(*(Capsule*)geoA, *xfA, *(Circle*)geoB, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:545](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Capsule](Capsule.md), [Circle](Circle.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Transform](Transform.md)

## BufCpCp

- 签名:

```csharp
private static void BufCpCp( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideCapsules(*(Capsule*)geoA, *xfA, *(Capsule*)geoB, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:553](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Capsule](Capsule.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Transform](Transform.md)

## BufSC

- 签名:

```csharp
private static void BufSC( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideSegmentAndCircle(*(Segment*)geoA, *xfA, *(Circle*)geoB, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:561](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Circle](Circle.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Segment](Segment.md), [Transform](Transform.md)

## BufSCp

- 签名:

```csharp
private static void BufSCp( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideSegmentAndCapsule(*(Segment*)geoA, *xfA, *(Capsule*)geoB, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:569](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Capsule](Capsule.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Segment](Segment.md), [Transform](Transform.md)

## BufPC

- 签名:

```csharp
private static void BufPC( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollidePolygonAndCircle(*(Polygon*)geoA, *xfA, *(Circle*)geoB, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:577](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Circle](Circle.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Transform](Transform.md)

## BufPCp

- 签名:

```csharp
private static void BufPCp( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollidePolygonAndCapsule(*(Polygon*)geoA, *xfA, *(Capsule*)geoB, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:585](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[Capsule](Capsule.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Transform](Transform.md)

## BufSP

- 签名:

```csharp
private static void BufSP( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold)
```

- 源码位置: [Collision/CollideDispatch.cs:593](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var m`.
2. 更新 `*manifold`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Segment](Segment.md), [Transform](Transform.md)

## BufPP

- 签名:

```csharp
private static void BufPP( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollidePolygons(*(Polygon*)geoA, *xfA, *(Polygon*)geoB, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:607](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Transform](Transform.md)

## BufChC

- 签名:

```csharp
private static void BufChC( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold) => *manifold = ManifoldFunc.CollideChainSegmentAndCircle(*(ChainSegment*)geoA, *xfA, *(Circle*)geoB, *xfB);
```

- 源码位置: [Collision/CollideDispatch.cs:615](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold)` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[ChainSegment](ChainSegment.md), [Circle](Circle.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Transform](Transform.md)

## BufChCp

- 签名:

```csharp
private static void BufChCp( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold)
```

- 源码位置: [Collision/CollideDispatch.cs:623](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `DistanceCache localCache`.
2. 更新 `*manifold`.
3. 执行 `*(ChainSegment*)geoA, *xfA, *(Capsule*)geoB, *xfB, ref localCache);`.
4. 更新 `*cache`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Capsule](Capsule.md), [ChainSegment](ChainSegment.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Transform](Transform.md)

## BufChP

- 签名:

```csharp
private static void BufChP( byte* geoA, Transform* xfA, byte* geoB, Transform* xfB, DistanceCache* cache, Manifold* manifold)
```

- 源码位置: [Collision/CollideDispatch.cs:636](../Collision/CollideDispatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoA` | byte* | 调用方传入的业务参数。 |
| `xfA` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `geoB` | byte* | 调用方传入的业务参数。 |
| `xfB` | [Transform](Transform.md)* | 调用方传入的业务参数。 |
| `cache` | [DistanceCache](DistanceCache.md)* | 调用方传入的业务参数。 |
| `manifold` | [Manifold](Manifold.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `DistanceCache localCache`.
2. 更新 `*manifold`.
3. 执行 `*(ChainSegment*)geoA, *xfA, *(Polygon*)geoB, *xfB, ref localCache);`.
4. 更新 `*cache`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ChainSegment](ChainSegment.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Transform](Transform.md)
