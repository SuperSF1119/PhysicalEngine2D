# C# 高性能编程：避免 Bank 碰撞与 Set 碰撞编码原则

> 适用场景：Unity DOTS / Burst / NativeArray / unsafe 高性能 C# 代码  
> 项目背景：定点物理引擎（FixedBox2DV3）中的内存布局与缓存优化

---

## 目录

1. [基础概念](#1-基础概念)
2. [Set 碰撞（Cache Set Conflict）](#2-set-碰撞cache-set-conflict)
3. [Bank 碰撞（Memory Bank Conflict）](#3-bank-碰撞memory-bank-conflict)
4. [C# 编码原则](#4-c-编码原则)
5. [实战案例分析](#5-实战案例分析)
6. [检测与验证工具](#6-检测与验证工具)
7. [速查表](#7-速查表)

---

## 1. 基础概念

### 1.1 CPU 缓存结构简述

现代 CPU 的缓存（L1/L2/L3）采用 **N 路组相联（N-way Set Associative）** 结构：

```
┌─────────────────────────────────────────────────┐
│                 Cache (例: L1 32KB)              │
├────────┬────────┬────────┬────────┬─────────────┤
│ Set 0  │ Way 0  │ Way 1  │ Way 2  │ Way 3  (4路)│
│ Set 1  │ Way 0  │ Way 1  │ Way 2  │ Way 3       │
│ Set 2  │ Way 0  │ Way 1  │ Way 2  │ Way 3       │
│  ...   │  ...   │  ...   │  ...   │  ...        │
│ Set 63 │ Way 0  │ Way 1  │ Way 2  │ Way 3       │
└────────┴────────┴────────┴────────┴─────────────┘
```

- **Cache Line（缓存行）**：通常 64 字节，是缓存读写的最小单位
- **Set（组）**：内存地址通过取模映射到特定的 Set
- **Way（路）**：每个 Set 中可以同时容纳的缓存行数量（关联度）
- **Bank（体）**：缓存内部的并行访问通道

### 1.2 地址映射公式

```
Set Index = (内存地址 / Cache Line Size) % Set 数量
```

例：L1 Data Cache = 32KB, **4-way**, 64B line → 共 **128** 个 Set  
映射步长（Critical Stride）= 128 × 64 = **8192 字节**

这意味着：**地址相差 8192 字节整数倍的数据会映射到同一个 Set**。  
**4-way 意味着每个 Set 仅能同时容纳 4 条缓存行，碰撞阈值极低。**

---

## 2. Set 碰撞（Cache Set Conflict）

### 2.1 什么是 Set 碰撞

当程序频繁访问的多个内存地址**恰好映射到同一个 Cache Set** 时，由于 Way 数有限（通常 4~16 路），这些缓存行会互相驱逐，导致：

- 即使总缓存容量远未耗尽，依然频繁 Cache Miss
- 也称为 **Conflict Miss（冲突缺失）** 或 **Thrashing（抖动）**

### 2.2 典型触发场景

#### 场景 A：Power-of-2 大小的多数组并行遍历

```csharp
// ❌ 危险：两个数组大小是 2 的幂次的整数倍
NativeArray<FP> posX = new NativeArray<FP>(4096, Allocator.TempJob);  // 32KB
NativeArray<FP> posY = new NativeArray<FP>(4096, Allocator.TempJob);  // 32KB
NativeArray<FP> velX = new NativeArray<FP>(4096, Allocator.TempJob);  // 32KB

// 遍历时 posX[i], posY[i], velX[i] 极可能映射到同一 Cache Set
for (int i = 0; i < count; i++)
{
    posX[i] += velX[i] * dt;
    posY[i] += velY[i] * dt;
}
```

**原因**：当数组大小恰好是 Critical Stride（4096B）的整数倍时，`posX[i]` 和 `posY[i]` 的地址偏差是 4096 的倍数，映射到完全相同的 Cache Set。

#### 场景 B：大步长的跳跃访问（Stride Access）

```csharp
// ❌ 危险：步长恰好等于 Critical Stride 时触发 Set 碰撞
int stride = 512; // 对于 8 字节元素, 512 * 8 = 4096
for (int i = 0; i < count; i++)
{
    data[i * stride] = Process(data[i * stride]);
}
```

#### 场景 C：矩阵列遍历

```csharp
// ❌ 列主序访问行主序存储的矩阵 → 步长 = 行宽
float[,] matrix = new float[1024, 1024]; // 行宽 4096 字节
for (int col = 0; col < 1024; col++)
    for (int row = 0; row < 1024; row++)
        sum += matrix[row, col]; // 步长 = 1024 * 4 = 4096B → 全部冲突
```

### 2.3 如何避免 Set 碰撞

**原则 1：为 SoA 数组添加 Padding（填充）**

```csharp
// ✅ 每个数组额外分配若干 Cache Line 的填充
const int PAD_LINES = 8; // 8 × 64B = 512B 填充
const int PAD_ELEMENTS = PAD_LINES * 64 / sizeof(long); // 对 FP (8 bytes)

int paddedSize = count + PAD_ELEMENTS;

NativeArray<long> velDeltaX = new NativeArray<long>(paddedSize, allocator);
NativeArray<long> velDeltaY = new NativeArray<long>(paddedSize, allocator);
NativeArray<long> angVelDelta = new NativeArray<long>(paddedSize + PAD_ELEMENTS, allocator);
```

**原则 2：避免 2 的幂次大小的分配**

```csharp
// ❌
int capacity = 1024;

// ✅ 加一个小偏移打破 2^N 对齐
int capacity = 1024 + 16;
```

**原则 3：SoA 字段交错存储（Hybrid SoA）**

如果独立数组会 Set 碰撞，可以将高频一起访问的字段打包为小结构体：

```csharp
// ✅ 将同时访问的字段打包为一个紧凑块（Mini-AoS inside SoA）
[StructLayout(LayoutKind.Sequential)]
public struct BodyVelocity
{
    public long vx;
    public long vy;
    public long angVel;
    // 24 字节，同一 cache line 内即可满足
}

NativeArray<BodyVelocity> velocities = new NativeArray<BodyVelocity>(count, allocator);
```

**原则 4：循环分块（Loop Tiling / Blocking）**

```csharp
// ✅ 分块处理，每块的工作集小于 L1 容量
const int TILE = 64;
for (int t = 0; t < count; t += TILE)
{
    int end = Math.Min(t + TILE, count);
    for (int i = t; i < end; i++)
    {
        posX[i] += velX[i] * dt;
        posY[i] += velY[i] * dt;
    }
}
```

---

## 3. Bank 碰撞（Memory Bank Conflict）

### 3.1 什么是 Bank 碰撞

现代 CPU 缓存内部被划分为多个 **Bank**（通常 4~16 个），每个 Bank 可以独立服务一次读/写。
当**同一周期内的多次访问落入同一 Bank** 时，访问必须串行化，导致吞吐量下降。

Bank 的映射规则通常为：

```
Bank Index = (字节地址 / 粒度) % Bank 数量
```

粒度通常为 4 或 8 字节（32-bit / 64-bit word），Bank 数量通常为 4~16。

### 3.2 在 C# 中何时需要关注 Bank 碰撞

Bank 碰撞在以下场景中尤为重要：

1. **SIMD 宽度加载**：当使用 `Vector128<T>` / `Vector256<T>` / `FPW4` 从多个不连续地址加载数据时
2. **多端口 L1 Cache**：现代 CPU L1 通常支持 2 次读 + 1 次写 / 周期，Bank 冲突会降低此并行度
3. **Compute Shader / GPU 共享内存**：如果项目涉及 GPU 计算，共享内存的 Bank 冲突影响极大

### 3.3 典型触发场景

#### 场景 A：SIMD gather 中的等步长访问

```csharp
// ❌ 4 个地址间隔 = Bank 数量 × 粒度 → 全部落入同一 Bank
// 假设 16 个 Bank, 8 字节粒度 → 步长 128 字节全冲突
FPW4 gathered;
gathered.v0 = data[i];           // Bank X
gathered.v1 = data[i + 16];     // Bank X (偏移 128B)
gathered.v2 = data[i + 32];     // Bank X (偏移 256B)
gathered.v3 = data[i + 48];     // Bank X (偏移 384B)
```

#### 场景 B：结构体内 SIMD 对齐导致的 Bank 冲突

```csharp
// ❌ 字段对齐后恰好落在同一 Bank 偏移
[StructLayout(LayoutKind.Explicit, Size = 128)]
public struct ContactBlock
{
    [FieldOffset(0)]   public FPW4 normalImpulse;   // 32 bytes
    [FieldOffset(32)]  public FPW4 tangentImpulse;   // 32 bytes
    [FieldOffset(64)]  public FPW4 normalMass;        // 32 bytes
    [FieldOffset(96)]  public FPW4 tangentMass;       // 32 bytes
}
// 如果同时访问 normalImpulse.v0 和 normalMass.v0，偏移差 = 64B
// 在部分微架构上，这恰好 Bank 碰撞
```

### 3.4 如何避免 Bank 碰撞

**原则 5：SIMD gather/scatter 使用连续或交错地址**

```csharp
// ✅ 使用连续布局：4 个通道的数据在内存中紧邻
// 而非 stride = bodyCount 的跳跃布局
[StructLayout(LayoutKind.Sequential)]
public struct SimdContactBlock
{
    // 4 个 lane 的同一字段紧邻存储
    public long normalImpulse0, normalImpulse1, normalImpulse2, normalImpulse3;
    public long tangentImpulse0, tangentImpulse1, tangentImpulse2, tangentImpulse3;
    // ...
}
```

**原则 6：结构体大小避免 Bank 数量的整数倍**

```csharp
// ❌ 结构体大小 = 128 字节（16 banks × 8B 的整数倍）
[StructLayout(LayoutKind.Sequential)]
public struct BadStruct { /* 128 bytes total */ }

// ✅ 加入填充使大小不是 Bank 步长的倍数
[StructLayout(LayoutKind.Sequential)]
public struct GoodStruct
{
    // ... 核心数据 128 bytes ...
    private long _pad; // +8B = 136 bytes, 不再是 128 的倍数
}
```

**原则 7：SoA scatter/gather 时交错 Bank 偏移**

```csharp
// ✅ 在 BodyStateSoA 中，确保同一迭代访问的多个列
//    的基地址差不是 Bank 步长的整数倍
//    实践中：为不同列分配时加入不同的对齐偏移

int bankOffsetElements = 3; // 错开 3 个元素（24 字节），打破 Bank 对齐
NativeArray<long> col0 = Alloc(count);
NativeArray<long> col1 = Alloc(count + bankOffsetElements); // 基地址天然偏移
```

---

## 4. C# 编码原则汇总

### 4.1 结构体设计原则

| 编号 | 原则 | 说明 |
|------|------|------|
| S1 | **同时访问的字段放在同一个 Cache Line** | 一个 cache line = 64B，确保热字段相邻 |
| S2 | **结构体大小避免恰好是 2^N（N ≥ 6）** | 避免 64, 128, 256, 512, 4096 等精确大小 |
| S3 | **冷热分离** | 高频访问的字段（position, velocity）和低频字段（userData, flags）分开存放 |
| S4 | **[StructLayout(Sequential)]显式控制** | 不依赖编译器的默认布局，确保内存对齐可预测 |
| S5 | **对齐到 Cache Line 边界** | 关键数组的首元素对齐到 64B 边界 |

```csharp
// ✅ 示例：热/冷分离
[StructLayout(LayoutKind.Sequential)]
public struct BodyHot  // 热数据：每帧每次迭代都访问
{
    public FVector2 position;  // 16B
    public FP rotation;        // 8B
    public FVector2 velocity;  // 16B
    public FP angularVelocity; // 8B
    // total = 48B, 一个 cache line 内
}

[StructLayout(LayoutKind.Sequential)]
public struct BodyCold  // 冷数据：仅偶尔访问
{
    public int userData;
    public BodyFlags flags;
    public FP mass;
    public FP inertia;
}
```

### 4.2 数组与内存分配原则

| 编号 | 原则 | 说明 |
|------|------|------|
| A1 | **SoA 列之间插入 Padding** | 避免多列同时 Set 碰撞 |
| A2 | **分配大小加偏移** | `count + 小常数` 打破 2^N 对齐 |
| A3 | **控制工作集大小** | 单次循环的工作集 ≤ L1 大小（32~48KB） |
| A4 | **NativeArray 对齐分配** | 使用 `UnsafeUtility.Malloc` 指定 64B 对齐 |
| A5 | **预取（Prefetch）** | 在可能时使用 `Unsafe.Prefetch` 预热下一批数据 |

```csharp
// ✅ 示例：SoA 分配加 Padding
public static NativeArray<T> AllocPadded<T>(int count, Allocator alloc) where T : unmanaged
{
    int padElements = (64 / UnsafeUtility.SizeOf<T>()) * 2; // 2 个 cache line 的 pad
    return new NativeArray<T>(count + padElements, alloc);
}
```

### 4.3 循环与访问模式原则

| 编号 | 原则 | 说明 |
|------|------|------|
| L1 | **顺序访问优先** | 线性遍历 → 硬件预取器最有效 |
| L2 | **避免 Power-of-2 步长** | 步长 = 2^N × elementSize 是 Set 碰撞高危 |
| L3 | **循环分块** | 大数组分块处理，每块 fit L1 |
| L4 | **减少同时活跃的数组数** | 一个循环内同时访问的独立数组 ≤ Cache Way 数 |
| L5 | **内层循环访问连续内存** | 多维遍历时，内层循环走最内层维度 |

```csharp
// ❌ 同时访问 8 个独立数组（可能超过 L1 Way 数）
for (int i = 0; i < n; i++)
{
    result[i] = a[i] + b[i] + c[i] + d[i] + e[i] + f[i] + g[i] + h[i];
}

// ✅ 拆分为多趟，每趟访问的数组数 ≤ 4
for (int i = 0; i < n; i++)
    temp[i] = a[i] + b[i] + c[i] + d[i];
for (int i = 0; i < n; i++)
    result[i] = temp[i] + e[i] + f[i] + g[i] + h[i];
```

### 4.4 SIMD 相关原则

| 编号 | 原则 | 说明 |
|------|------|------|
| V1 | **SIMD lane 数据连续存储** | `[lane0, lane1, lane2, lane3]` 紧邻 |
| V2 | **避免 gather 步长 = Bank 数 × 粒度** | 特别是 128B / 256B 步长 |
| V3 | **SoA ↔ AoS 转换集中处理** | Scatter/Gather 统一做，减少离散访问 |
| V4 | **`stackalloc` 用于临时 SIMD 缓冲** | 在栈上分配临时宽度缓冲 |

---

## 5. 实战案例分析

### 5.1 案例：BodyStateSoA 的 Set 碰撞风险

当前项目中 `BodyStateSoA` 将 Body 的状态拆分为多个 `NativeArray<long>` 列：

```
列 0: velDeltaX   → 基地址 A
列 1: velDeltaY   → 基地址 B
列 2: angVelDelta → 基地址 C
```

如果 `count` 恰好是 1024（1024 × 8B = 8192B = L1 Critical Stride），则：

```
velDeltaX[i] 地址 = A + i × 8
velDeltaY[i] 地址 = B + i × 8

若 B - A = 8192（即 count=1024 且分配连续），
则 velDeltaX[i] 和 velDeltaY[i] 映射到同一个 Cache Set！
（4-way 下仅能容纳 4 条同 Set 缓存行，极易驱逐）
```

**修复方案**：

```csharp
// 在 ScatterAoSToSoA 分配时加入 padding
int padCount = count + 9; // 9 个 long = 72B ≈ 1+ cache lines
var velDeltaX   = new NativeArray<long>(padCount, allocator);
var velDeltaY   = new NativeArray<long>(padCount, allocator);
var angVelDelta = new NativeArray<long>(padCount, allocator);
```

### 5.2 案例：ContactConstraintFPW4 的 Bank 碰撞风险

在 SIMD 约束求解中，`ContactConstraintFPW4` 需要同时访问：

```
normalImpulse (FPW4)  → 32 bytes
tangentImpulse (FPW4) → 32 bytes
normalMass (FPW4)     → 32 bytes
```

如果这些字段在结构体内偏移恰好 = 32B × K（K 为整数），在 8-Bank L1 上：

```
Bank(offset 0)  = 0 / 8 % 8 = 0
Bank(offset 32) = 32 / 8 % 8 = 0  ← 碰撞！
Bank(offset 64) = 64 / 8 % 8 = 0  ← 碰撞！
```

**修复方案**：

```csharp
[StructLayout(LayoutKind.Sequential)]
public struct ContactConstraintFPW4
{
    public FPW4 normalImpulse;     // offset  0, Bank 0
    public long _pad0;             // offset 32, 插入 8B 偏移
    public FPW4 tangentImpulse;    // offset 40, Bank 5
    public long _pad1;             // offset 72, 插入 8B 偏移
    public FPW4 normalMass;        // offset 80, Bank 2 ✅ 不碰撞
}
```

### 5.3 案例：NativeDynamicTree 遍历的 Set 碰撞

树节点如果按层序存储，父子节点的地址差可能是 2^N：

```
Level 0: node[0]        → Set X
Level 1: node[1], [2]   
Level 2: node[3]...[6]
...
```

当树深度较大时，每次查询从根到叶的路径可能多次命中同一 Set。

**修复方案**：

- 使用 **Van Emde Boas 布局**或 **BFS 块布局**
- 节点大小添加 padding 使其不是 2^N
- 把节点按查询路径重排（Cache-Oblivious 布局）

---

## 6. 检测与验证工具

### 6.1 硬件性能计数器

| 工具 | 用法 |
|------|------|
| **Intel VTune** | 查看 `L1D.REPLACEMENT`、`MEM_LOAD_RETIRED.L1_MISS` |
| **perf stat** (Linux) | `perf stat -e L1-dcache-load-misses` |
| **AMD uProf** | 类似 VTune 的 Cache 分析 |

### 6.2 代码级验证

```csharp
// 运行时检查两个 NativeArray 的基地址是否 Set 冲突
public static bool CheckSetConflict<T>(NativeArray<T> a, NativeArray<T> b,
    int cacheSize = 32768, int ways = 8, int lineSize = 64) where T : unmanaged
{
    long addrA = (long)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(a);
    long addrB = (long)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(b);

    int sets = cacheSize / (ways * lineSize);
    int criticalStride = sets * lineSize; // e.g. 4096

    long diff = Math.Abs(addrA - addrB);
    return (diff % criticalStride) == 0;
}
```

### 6.3 静态分析 Checklist

在 Code Review 时检查：

- [ ] SoA 列数组大小是否为 2^N？
- [ ] 同一循环内访问的独立数组数是否超过 L1 Way 数？
- [ ] 结构体大小是否恰好为 64 / 128 / 256 / 512 / 4096？
- [ ] SIMD gather 的步长是否为 2^N × 元素大小？
- [ ] 热循环的工作集是否超过 L1 大小？
- [ ] stackalloc 临时缓冲是否与热数据产生 Set 冲突？

---

## 7. 速查表

```
┌─────────────────────────────────────────────────────────────────┐
│                    Cache 碰撞速查决策树                          │
├─────────────────────────────────────────────────────────────────┤
│                                                                 │
│  访问多个数组？ ──Yes──→ 数组大小是 2^N？ ──Yes──→ ⚠️ Set碰撞  │
│       │                      │                     风险！       │
│       No                     No                  加 Padding     │
│       │                      │                                  │
│       ▼                      ▼                                  │
│  步长访问？──Yes──→ 步长 = Critical ──Yes──→ ⚠️ Set碰撞风险！  │
│       │             Stride?           改用分块或随机化步长      │
│       No                                                        │
│       │                                                         │
│       ▼                                                         │
│  SIMD gather？──Yes──→ 地址间隔 = ──Yes──→ ⚠️ Bank碰撞风险！  │
│       │                Bank步长倍数?       改用连续/交错布局    │
│       No                                                        │
│       │                                                         │
│       ▼                                                         │
│  结构体数组？──Yes──→ 大小 = 2^N ──Yes──→ ⚠️ 双重碰撞风险！   │
│                      (≥64B)?            加 pad 字段             │
│                                                                 │
└─────────────────────────────────────────────────────────────────┘

关键数字速记:
  • L1 Cache Line = 64 bytes
  • L1 参数 = 32KB, 4-way → 128 Sets → Critical Stride = 8192B
  • L2 典型大小 = 256KB~1MB
  • Bank 数量 = 4~16 (微架构相关)
  • SIMD 宽度: SSE=16B, AVX=32B, AVX-512=64B
```

---

## 附：项目特定建议

针对 **FixedBox2DV3** 物理引擎：

1. **`BodyStateSoA`**：在 `ScatterAoSToSoA` 中为各列添加 padding 分配
2. **`PipelineContext` 的多个 `NativeArray`**：验证基地址间距是否为 Critical Stride 整数倍
3. **`ContactConstraintFPW4`**：检查结构体总大小和字段偏移的 Bank 冲突
4. **`NativeDynamicTree`**：节点大小建议设为非 2^N（如 72B 而非 64B）
5. **`ArrayMemManager`**：`_next` 数组扩容时考虑非 2^N 的容量增长策略
6. **Solver 迭代**：constraint graph 的每个 color 批次的工作集应 ≤ L1 大小

---

*文档版本: 1.0 | 最后更新: 2026-03-22*
