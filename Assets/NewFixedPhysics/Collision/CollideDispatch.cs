// ═══════════════════════════════════════════════════════════════════════════════
// CollideDispatch.cs
// 计划归属: impl-m02 — M02 多边形碰撞 SAT+GJK (碰撞函数分发表)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/CollideDispatch.md
// 功能概述: 碰撞对分发表。将 (ShapeType, ShapeType) 映射到对应的 ManifoldFunc 碰撞函数。
//          零虚调用, 零分支, Burst 全管线兼容。
//          核心结构:
//          - CollideDispatchTable: blittable struct (fixed long[25] 存储 FunctionPointer),
//            可直接传入 Burst Job, 零 managed 引用。
//          - 双表: Table (UnionShape + Transform, CCD/WorldQuery 用)
//                  BufferTable (byte* + Transform, NarrowPhasePerCellJob 热路径用)
//          - 初始化: BurstCompiler.CompileFunctionPointer 编译 12×2=24 个 Burst 函数指针。
//          - 分发: FunctionPointer.Invoke, Burst 内联消除间接调用开销。
//          矩阵下三角有效 (typeA >= typeB), 自动排序 + Manifold 翻转。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Burst;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Burst 兼容委托类型                                                   ║
    // ║ 计划: impl-m02 — M02 碰撞分发 Burst 函数指针                        ║
    // ║ 文档: Docs/Modules/M02/CollideDispatch.md                           ║
    // ║ 功能: 定义碰撞函数签名, 供 BurstCompiler.CompileFunctionPointer 使用  ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 标准碰撞函数委托 (Burst 兼容)。
    /// <para>功能: CCD (#10) / WorldQuery 等非 buffer 场景使用。</para>
    /// </summary>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public unsafe delegate void CollideFunc(
        UnionShape* shapeA, Transform* xfA,
        UnionShape* shapeB, Transform* xfB,
        DistanceCache* cache, Manifold* manifold);

    /// <summary>
    /// Buffer-native 碰撞函数委托 (Burst 兼容)。
    /// <para>功能: NarrowPhasePerCellJob 热路径使用。几何数据通过 byte* 传入,
    /// 各 entry 内部零拷贝 cast 为类型化 struct。</para>
    /// </summary>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public unsafe delegate void BufferCollideFunc(
        byte* geoA, Transform* xfA,
        byte* geoB, Transform* xfB,
        DistanceCache* cache, Manifold* manifold);

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ CollideDispatchTable — Blittable 碰撞分发表                          ║
    // ║ 计划: impl-m02 — M02 碰撞分发 (Burst 全管线, 零 managed)            ║
    // ║ 文档: Docs/Modules/M02/CollideDispatch.md                           ║
    // ║ 功能: fixed long[25] 存储 FunctionPointer 的 IntPtr 值              ║
    // ║       可作为 Burst Job 字段直接传入, 零 GC, 零 managed 引用          ║
    // ║ 持有者: PhysicsWorld (创建后传入各 System/Job)                        ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Blittable 碰撞分发表。存储 12×2 个 Burst 函数指针 (Table + BufferTable)。
    /// <para>fixed long[25] 内部存储 FunctionPointer 的原始 IntPtr, 
    /// 无 managed 引用, 可安全传入 Burst Job。</para>
    /// <para>PhysicsWorld.Create 时由 CollideDispatch.CreateTable() 初始化一次,
    /// 随后传入 NarrowPhasePerCellJob / CCDSystem / WorldQuery 等。</para>
    /// </summary>
    public unsafe struct CollideDispatchTable
    {
        private const int N = 5;
        private const int TableSize = N * N;

        /// <summary>标准碰撞函数指针 (IntPtr as long), CCD/WorldQuery 用</summary>
        private fixed long _table[TableSize];

        /// <summary>Buffer-native 碰撞函数指针 (IntPtr as long), NarrowPhasePerCellJob 用</summary>
        private fixed long _bufferTable[TableSize];

        /// <summary>
        /// 设置标准碰撞函数表 entry。
        /// <para>功能: 初始化时由 CollideDispatch.CreateTable 内部调用。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void SetTable(int idx, FunctionPointer<CollideFunc> fp)
        {
            _table[idx] = (long)fp.Value;
        }

        /// <summary>
        /// 设置 Buffer-native 碰撞函数表 entry。
        /// <para>功能: 初始化时由 CollideDispatch.CreateTable 内部调用。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void SetBufferTable(int idx, FunctionPointer<BufferCollideFunc> fp)
        {
            _bufferTable[idx] = (long)fp.Value;
        }

        /// <summary>
        /// 调用标准碰撞函数 (CCD/WorldQuery 用)。
        /// <para>功能: 从 fixed buffer 重建 FunctionPointer 并 Invoke。
        /// Burst 内联消除间接调用开销。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Manifold InvokeTable(int idx,
            in UnionShape a, in Transform xfA,
            in UnionShape b, in Transform xfB,
            ref DistanceCache cache)
        {
            UnionShape localA = a;
            Transform localXfA = xfA;
            UnionShape localB = b;
            Transform localXfB = xfB;
            DistanceCache localCache = cache;
            Manifold manifold = default;

            new FunctionPointer<CollideFunc>((IntPtr)_table[idx])
                .Invoke(&localA, &localXfA, &localB, &localXfB, &localCache, &manifold);

            cache = localCache;
            return manifold;
        }

        /// <summary>
        /// 调用 Buffer-native 碰撞函数 (NarrowPhasePerCellJob 用)。
        /// <para>功能: 从 fixed buffer 重建 FunctionPointer 并 Invoke。
        /// Burst 内联消除间接调用开销。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Manifold InvokeBufferTable(int idx,
            byte* geoA, in Transform xfA,
            byte* geoB, in Transform xfB,
            ref DistanceCache cache)
        {
            Transform localXfA = xfA;
            Transform localXfB = xfB;
            DistanceCache localCache = cache;
            Manifold manifold = default;

            new FunctionPointer<BufferCollideFunc>((IntPtr)_bufferTable[idx])
                .Invoke(geoA, &localXfA, geoB, &localXfB, &localCache, &manifold);

            cache = localCache;
            return manifold;
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ CollideDispatch — 碰撞分发静态 API + 初始化                          ║
    // ║ 计划: impl-m02 — M02 碰撞函数分发                                   ║
    // ║ 文档: Docs/Modules/M02/CollideDispatch.md                           ║
    // ║ 功能: CreateTable 初始化 + Collide/CollideFromBuffer 分发 API        ║
    // ║ 调用者: PhysicsWorld.Create (初始化)                                 ║
    // ║         NarrowPhasePerCellJob (CollideFromBuffer 热路径)              ║
    // ║         CCDSystem (#10) / WorldQuery (Collide 标准路径)               ║
    // ║ 性能: 查表 ~5 cycles + Transform 重建 ~4 cycles = ~9 cycles 额外开销 ║
    // ║ 矩阵: 5×5 下三角, 12 有效 entry, 3 null (不可达碰撞对)              ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 碰撞分发表的初始化和分发 API。
    /// <para>CreateTable: 编译 24 个 Burst 函数指针, 返回 blittable CollideDispatchTable。</para>
    /// <para>Collide / CollideFromBuffer: 分发碰撞检测, 自动排序 + Manifold 翻转。</para>
    /// </summary>
    [BurstCompile]
    public static unsafe class CollideDispatch
    {
        private const int N = 5;

        // ═════════════════════════════════════════════════════════════════════
        // 初始化
        // ═════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建并初始化碰撞分发表。编译 12×2=24 个 Burst 函数指针。
        /// <para>功能: PhysicsWorld.Create 时调用一次。返回的 CollideDispatchTable
        /// 为 blittable struct, 存入 PhysicsWorld 后传入各 Burst Job。</para>
        /// <para>内部: BurstCompiler.CompileFunctionPointer 将每个 [BurstCompile] 标记的
        /// wrapper 方法编译为原生函数指针, Burst AOT 后可内联消除间接调用。</para>
        /// </summary>
        /// <returns>初始化完成的 blittable 碰撞分发表</returns>
        public static CollideDispatchTable CreateTable()
        {
            var t = new CollideDispatchTable();

            // ─── Table (标准碰撞函数, UnionShape 输入, CCD/WorldQuery 用) ───
            t.SetTable(0 * N + 0, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapCC));
            t.SetTable(1 * N + 0, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapCpC));
            t.SetTable(1 * N + 1, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapCpCp));
            t.SetTable(2 * N + 0, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapSC));
            t.SetTable(2 * N + 1, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapSCp));
            t.SetTable(3 * N + 0, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapPC));
            t.SetTable(3 * N + 1, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapPCp));
            t.SetTable(3 * N + 2, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapSP));
            t.SetTable(3 * N + 3, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapPP));
            t.SetTable(4 * N + 0, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapChC));
            t.SetTable(4 * N + 1, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapChCp));
            t.SetTable(4 * N + 3, BurstCompiler.CompileFunctionPointer<CollideFunc>(WrapChP));

            // ─── BufferTable (buffer-native, byte* 输入, NarrowPhasePerCellJob 用) ───
            t.SetBufferTable(0 * N + 0, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufCC));
            t.SetBufferTable(1 * N + 0, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufCpC));
            t.SetBufferTable(1 * N + 1, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufCpCp));
            t.SetBufferTable(2 * N + 0, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufSC));
            t.SetBufferTable(2 * N + 1, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufSCp));
            t.SetBufferTable(3 * N + 0, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufPC));
            t.SetBufferTable(3 * N + 1, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufPCp));
            t.SetBufferTable(3 * N + 2, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufSP));
            t.SetBufferTable(3 * N + 3, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufPP));
            t.SetBufferTable(4 * N + 0, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufChC));
            t.SetBufferTable(4 * N + 1, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufChCp));
            t.SetBufferTable(4 * N + 3, BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufChP));

            return t;
        }

        // ═════════════════════════════════════════════════════════════════════
        // API 1: 标准分发 (UnionShape + Transform)
        // 功能: CCD (#10) / WorldQuery 使用
        // ═════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 执行碰撞检测。自动处理 typeA/typeB 排序和 Manifold 法线翻转。
        /// <para>功能: CCD (#10)、WorldQuery 等场景使用。Burst 兼容。</para>
        /// <para>性能: ~5 cycles 额外开销 (排序检查 + FunctionPointer.Invoke)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold Collide(
            ref CollideDispatchTable table,
            ShapeType typeA, ShapeType typeB,
            in UnionShape shapeA, in Transform xfA,
            in UnionShape shapeB, in Transform xfB,
            ref DistanceCache cache)
        {
            bool swapped = (byte)typeA < (byte)typeB;
            if (swapped)
            {
                int idx = (byte)typeB * N + (byte)typeA;
                var manifold = table.InvokeTable(idx, shapeB, xfB, shapeA, xfA, ref cache);
                return FlipManifold(manifold);
            }
            else
            {
                int idx = (byte)typeA * N + (byte)typeB;
                return table.InvokeTable(idx, shapeA, xfA, shapeB, xfB, ref cache);
            }
        }

        // ═════════════════════════════════════════════════════════════════════
        // API 2: Buffer-native 分发 (byte* + long 分量)
        // 功能: NarrowPhasePerCellJob 热路径
        // ═════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Buffer-native 碰撞分发。直接从 CellNarrowBuffer SoA 数据执行碰撞检测。
        /// <para>功能: NarrowPhasePerCellJob 热路径。Transform 从 4 个 FP.RawValue 重建,
        /// Geometry 由 BufferTable entry 零拷贝 cast。Burst 兼容。</para>
        /// <para>性能: ~9 cycles 额外开销 (Transform 重建 + 排序 + Invoke)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollideFromBuffer(
            ref CollideDispatchTable table,
            byte typeA, byte typeB,
            byte* geoA, long posXA, long posYA, long rotCA, long rotSA,
            byte* geoB, long posXB, long posYB, long rotCB, long rotSB,
            ref DistanceCache cache)
        {
            var xfA = TransformFromRaw(posXA, posYA, rotCA, rotSA);
            var xfB = TransformFromRaw(posXB, posYB, rotCB, rotSB);

            bool swapped = typeA < typeB;
            if (swapped)
            {
                var tmpType = typeA; typeA = typeB; typeB = tmpType;
                var tmpGeo = geoA;   geoA = geoB;   geoB = tmpGeo;
                var tmpXf = xfA;     xfA = xfB;     xfB = tmpXf;
            }

            int idx = typeA * N + typeB;
            var manifold = table.InvokeBufferTable(idx, geoA, xfA, geoB, xfB, ref cache);

            if (swapped)
                manifold = FlipManifold(manifold);

            return manifold;
        }

        // ═════════════════════════════════════════════════════════════════════
        // 内部辅助
        // ═════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 从 FP.RawValue 分量重建 Transform (栈上, 零分配)。
        /// <para>功能: CollideFromBuffer 内部使用。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Transform TransformFromRaw(long posX, long posY, long rotC, long rotS)
        {
            Transform xf;
            xf.P = new FVector2(FP.FromRaw(posX), FP.FromRaw(posY));
            xf.Q = new Rot(FP.FromRaw(rotC), FP.FromRaw(rotS));
            return xf;
        }

        /// <summary>
        /// 翻转 Manifold (交换 A/B 后恢复正确法线方向)。
        /// <para>功能: Normal 取反, AnchorA/B 交换。当分发自动排序交换了 A/B 后调用。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static Manifold FlipManifold(in Manifold m)
        {
            Manifold flipped = m;
            flipped.Normal = B2Math.Neg(m.Normal);

            if (m.PointCount >= 1)
            {
                flipped.Point1.AnchorA = m.Point1.AnchorB;
                flipped.Point1.AnchorB = m.Point1.AnchorA;
            }

            if (m.PointCount >= 2)
            {
                flipped.Point2.AnchorA = m.Point2.AnchorB;
                flipped.Point2.AnchorB = m.Point2.AnchorA;
            }

            return flipped;
        }

        /// <summary>
        /// 从 CellNarrowBuffer 的几何 Blob 数据构建 GJK DistanceProxy。
        /// <para>计划: impl-m08 — M08 Sensor 形状 (PreciseSensor GJK 路径)</para>
        /// <para>文档: Docs/Modules/M08/SensorOverlap.md §策略 B</para>
        /// <para>功能: 根据 shapeType 解析 GeometryBlob 内存布局, 提取顶点集和半径构建 DistanceProxy。
        /// 与 CCDSystem.BuildXxxProxyFromGeo 逻辑一致, 但作为公共方法供 NarrowPhase Sensor 分支使用。</para>
        /// <para>调用位置: NarrowPhasePerCellJob.ProcessSensorBatch4 (PreciseSensor 路径)。</para>
        /// <para>支持的形状: Circle (32B), Capsule (64B), Segment (32B), Polygon (288B), ChainSegment (96B)。
        /// 未知类型回退为零半径零顶点 proxy (不产生重叠)。</para>
        /// </summary>
        /// <param name="shapeType">形状类型 (ShapeType 枚举的 byte 值)</param>
        /// <param name="geoData">GeometryBlob 数据指针 (CellNarrowBuffer.GeometryBlobs + idx * MaxGeoSize)</param>
        /// <returns>构建完成的 DistanceProxy (包含顶点集和半径)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static DistanceProxy MakeProxyFromBuffer(byte shapeType, byte* geoData)
        {
            long* longs = (long*)geoData;

            switch (shapeType)
            {
                case (byte)ShapeType.Circle:
                {
                    FVector2 center = new FVector2(FP.FromRaw(longs[0]), FP.FromRaw(longs[1]));
                    FP radius = FP.FromRaw(longs[2]);
                    return DistanceFunc.MakeProxy(center, radius);
                }

                case (byte)ShapeType.Capsule:
                {
                    FVector2 c1 = new FVector2(FP.FromRaw(longs[0]), FP.FromRaw(longs[1]));
                    FVector2 c2 = new FVector2(FP.FromRaw(longs[2]), FP.FromRaw(longs[3]));
                    FP radius = FP.FromRaw(longs[4]);
                    FixedArray8<FVector2> verts = default;
                    verts[0] = c1;
                    verts[1] = c2;
                    return DistanceFunc.MakeProxy(in verts, 2, radius);
                }

                case (byte)ShapeType.Segment:
                {
                    FVector2 p1 = new FVector2(FP.FromRaw(longs[0]), FP.FromRaw(longs[1]));
                    FVector2 p2 = new FVector2(FP.FromRaw(longs[2]), FP.FromRaw(longs[3]));
                    FixedArray8<FVector2> verts = default;
                    verts[0] = p1;
                    verts[1] = p2;
                    return DistanceFunc.MakeProxy(in verts, 2, FP.Zero);
                }

                case (byte)ShapeType.Polygon:
                {
                    int count = *(int*)(geoData + 280);
                    if (count <= 0 || count > PhysicsConstants.MaxPolygonVertices)
                        return DistanceFunc.MakeProxy(FVector2.Zero, FP.Zero);

                    FP radius = FP.FromRaw(*(long*)(geoData + 272));
                    FixedArray8<FVector2> verts = default;
                    for (int v = 0; v < count; v++)
                    {
                        verts[v] = new FVector2(
                            FP.FromRaw(longs[v * 2]),
                            FP.FromRaw(longs[v * 2 + 1]));
                    }
                    return DistanceFunc.MakeProxy(in verts, count, radius);
                }

                case (byte)ShapeType.ChainSegment:
                {
                    FVector2 p1 = new FVector2(FP.FromRaw(longs[2]), FP.FromRaw(longs[3]));
                    FVector2 p2 = new FVector2(FP.FromRaw(longs[4]), FP.FromRaw(longs[5]));
                    FixedArray8<FVector2> verts = default;
                    verts[0] = p1;
                    verts[1] = p2;
                    return DistanceFunc.MakeProxy(in verts, 2, FP.Zero);
                }

                default:
                    return DistanceFunc.MakeProxy(FVector2.Zero, FP.Zero);
            }
        }

        // ═════════════════════════════════════════════════════════════════════
        // Table wrapper 函数 ([BurstCompile], UnionShape → ManifoldFunc)
        //
        // 每个 wrapper 由 BurstCompiler.CompileFunctionPointer 编译为原生函数指针。
        // 下三角表契约: a 的类型号 >= b 的类型号。
        // [3,2] 特殊: a=Polygon(3), b=Segment(2), ManifoldFunc 期望 (Segment, Polygon),
        //             wrapper 内交换 a/b 并翻转 Manifold。
        // ═════════════════════════════════════════════════════════════════════

        /// <summary>[0,0] CC: a=Circle, b=Circle。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapCC(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideCircles((*a).Circle, *xfA, (*b).Circle, *xfB);

        /// <summary>[1,0] CpC: a=Capsule, b=Circle。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapCpC(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideCapsuleAndCircle((*a).Capsule, *xfA, (*b).Circle, *xfB);

        /// <summary>[1,1] CpCp: a=Capsule, b=Capsule。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapCpCp(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideCapsules((*a).Capsule, *xfA, (*b).Capsule, *xfB);

        /// <summary>[2,0] SC: a=Segment, b=Circle。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapSC(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideSegmentAndCircle((*a).Segment, *xfA, (*b).Circle, *xfB);

        /// <summary>[2,1] SCp: a=Segment, b=Capsule。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapSCp(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideSegmentAndCapsule((*a).Segment, *xfA, (*b).Capsule, *xfB);

        /// <summary>[3,0] PC: a=Polygon, b=Circle。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapPC(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollidePolygonAndCircle((*a).Polygon, *xfA, (*b).Circle, *xfB);

        /// <summary>[3,1] PCp: a=Polygon, b=Capsule。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapPCp(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollidePolygonAndCapsule((*a).Polygon, *xfA, (*b).Capsule, *xfB);

        /// <summary>
        /// [3,2] SP: a=Polygon(3), b=Segment(2)。ManifoldFunc 期望 (Segment, Polygon)。
        /// 交换 a/b 调用, 翻转 Manifold 恢复 a→b 法线方向。
        /// </summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapSP(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
        {
            var m = ManifoldFunc.CollideSegmentAndPolygon((*b).Segment, *xfB, (*a).Polygon, *xfA);
            *manifold = FlipManifold(m);
        }

        /// <summary>[3,3] PP: a=Polygon, b=Polygon。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapPP(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollidePolygons((*a).Polygon, *xfA, (*b).Polygon, *xfB);

        /// <summary>[4,0] ChC: a=ChainSegment, b=Circle。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapChC(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideChainSegmentAndCircle((*a).ChainSegment, *xfA, (*b).Circle, *xfB);

        /// <summary>[4,1] ChCp: a=ChainSegment, b=Capsule (需 ref cache)。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapChCp(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
        {
            DistanceCache localCache = *cache;
            *manifold = ManifoldFunc.CollideChainSegmentAndCapsule(
                (*a).ChainSegment, *xfA, (*b).Capsule, *xfB, ref localCache);
            *cache = localCache;
        }

        /// <summary>[4,3] ChP: a=ChainSegment, b=Polygon (需 ref cache)。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(CollideFunc))]
        private static void WrapChP(
            UnionShape* a, Transform* xfA, UnionShape* b, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
        {
            DistanceCache localCache = *cache;
            *manifold = ManifoldFunc.CollideChainSegmentAndPolygon(
                (*a).ChainSegment, *xfA, (*b).Polygon, *xfB, ref localCache);
            *cache = localCache;
        }

        // ═════════════════════════════════════════════════════════════════════
        // BufferTable wrapper 函数 ([BurstCompile], byte* → ManifoldFunc)
        //
        // 零拷贝 cast: byte* → Circle*/Polygon*/... (Burst 消除 cast 开销)。
        // [3,2] 特殊: geoA=Polygon, geoB=Segment, 交换后翻转 Manifold。
        // ═════════════════════════════════════════════════════════════════════

        /// <summary>[0,0] BufCC: geoA=Circle, geoB=Circle。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufCC(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideCircles(*(Circle*)geoA, *xfA, *(Circle*)geoB, *xfB);

        /// <summary>[1,0] BufCpC: geoA=Capsule, geoB=Circle。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufCpC(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideCapsuleAndCircle(*(Capsule*)geoA, *xfA, *(Circle*)geoB, *xfB);

        /// <summary>[1,1] BufCpCp: geoA=Capsule, geoB=Capsule。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufCpCp(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideCapsules(*(Capsule*)geoA, *xfA, *(Capsule*)geoB, *xfB);

        /// <summary>[2,0] BufSC: geoA=Segment, geoB=Circle。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufSC(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideSegmentAndCircle(*(Segment*)geoA, *xfA, *(Circle*)geoB, *xfB);

        /// <summary>[2,1] BufSCp: geoA=Segment, geoB=Capsule。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufSCp(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideSegmentAndCapsule(*(Segment*)geoA, *xfA, *(Capsule*)geoB, *xfB);

        /// <summary>[3,0] BufPC: geoA=Polygon, geoB=Circle。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufPC(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollidePolygonAndCircle(*(Polygon*)geoA, *xfA, *(Circle*)geoB, *xfB);

        /// <summary>[3,1] BufPCp: geoA=Polygon, geoB=Capsule。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufPCp(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollidePolygonAndCapsule(*(Polygon*)geoA, *xfA, *(Capsule*)geoB, *xfB);

        /// <summary>
        /// [3,2] BufSP: geoA=Polygon(3), geoB=Segment(2)。ManifoldFunc 期望 (Segment, Polygon)。
        /// 交换 geoA/geoB 的类型解读, 翻转 Manifold 恢复 a→b 法线方向。
        /// </summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufSP(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
        {
            var m = ManifoldFunc.CollideSegmentAndPolygon(*(Segment*)geoB, *xfB, *(Polygon*)geoA, *xfA);
            *manifold = FlipManifold(m);
        }

        /// <summary>[3,3] BufPP: geoA=Polygon, geoB=Polygon。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufPP(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollidePolygons(*(Polygon*)geoA, *xfA, *(Polygon*)geoB, *xfB);

        /// <summary>[4,0] BufChC: geoA=ChainSegment, geoB=Circle。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufChC(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
            => *manifold = ManifoldFunc.CollideChainSegmentAndCircle(*(ChainSegment*)geoA, *xfA, *(Circle*)geoB, *xfB);

        /// <summary>[4,1] BufChCp: geoA=ChainSegment, geoB=Capsule (需 ref cache)。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufChCp(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
        {
            DistanceCache localCache = *cache;
            *manifold = ManifoldFunc.CollideChainSegmentAndCapsule(
                *(ChainSegment*)geoA, *xfA, *(Capsule*)geoB, *xfB, ref localCache);
            *cache = localCache;
        }

        /// <summary>[4,3] BufChP: geoA=ChainSegment, geoB=Polygon (需 ref cache)。</summary>
        [BurstCompile]
        [AOT.MonoPInvokeCallback(typeof(BufferCollideFunc))]
        private static void BufChP(
            byte* geoA, Transform* xfA, byte* geoB, Transform* xfB,
            DistanceCache* cache, Manifold* manifold)
        {
            DistanceCache localCache = *cache;
            *manifold = ManifoldFunc.CollideChainSegmentAndPolygon(
                *(ChainSegment*)geoA, *xfA, *(Polygon*)geoB, *xfB, ref localCache);
            *cache = localCache;
        }
    }
}
