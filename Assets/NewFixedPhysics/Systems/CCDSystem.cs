// ═══════════════════════════════════════════════════════════════════════════════
// CCDSystem.cs
// 计划归属: impl-m07 — M07 CCD/TOI (连续碰撞检测系统)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Module_07_CCD_TOI.md + Docs/Modules/M07/CCDPipeline.md
//           Docs/Modules/Infrastructure/PhysicsSystemGroup.md §3 / §4
// 功能概述: CCD 管线编排 (管线步骤 #10)。对 bullet/fast body 执行连续碰撞检测,
//          防止高速物体隧穿。流程:
//          1. 收集 bullet + IsFast body → bulletList
//          2. 对每个 bullet body 构建 Sweep (帧起始→帧结束)
//          3. 扩展 AABB 包含整条轨迹 → per-Cell BVH 查询候选碰撞体
//          4. 对每个候选 shape pair 调用 TimeOfImpact (M02 DistanceFunc)
//          5. 取最小 TOI fraction → 回退 body 到 TOI 时刻变换
//          策略 A (Box2D v3 风格): 仅回退位置, 不修改速度, 下帧 Solver 自然处理碰撞。
//          IJob 链式调度 (PhysicsSystemGroup.md §4 决策):
//            scatterHandle → CCDJob.Schedule(scatterHandle) → ccdHandle
//            → ClearSpeedFlags → BVHRefit → Sleep → Fork(#13 ‖ #14) → Complete()②
//          EnableContinuous == false 时返回上游 dependency 透传 (不截断 JobHandle 链)。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using CustomECS;

namespace CustomECS.Physics
{
   
    /// <summary>
    /// CCD 系统静态入口。管线步骤 #10, 在 FinalizePositions (#09) 之后执行。
    /// <para>计划: impl-m07 — M07 CCD/TOI</para>
    /// <para>文档: Docs/Modules/M07/CCDPipeline.md</para>
    /// <para>功能: 当 PhysicsSettings.EnableContinuous == true 时, 调度 CCDJob (IJob)
    /// 收集 bullet/fast body 并执行 TOI 碰撞检测 + 位置回退, 防止高速隧穿。</para>
    /// <para>链式调度: scatterHandle → CCDJob.Schedule(scatterHandle) → ccdHandle,
    /// 不引入额外 Complete 同步点, 由 Complete()② 统一等待。</para>
    /// </summary>
    public static unsafe class CCDSystem
    {
        public static string ss => "CCDSystem";
        /// <summary>
        /// 每个 bullet body 的最大候选碰撞体数量。超限截断, 保证 CCD 开销可控。
        /// <para>功能: 限制单 bullet 的 BroadPhase 查询结果, 防止极端场景 TOI 计算量爆炸。</para>
        /// </summary>
        internal const int MaxCandidatesPerBullet = 64;

        /// <summary>
        /// 最大 bullet body 数量 (每帧)。超限按 SimIndex 顺序截断。
        /// <para>功能: 全局 CCD 开销上限保护。20 bullet × 64 候选 = 1280 TOI ≈ 2-5ms。</para>
        /// </summary>
        internal const int MaxBulletsPerFrame = 20;

        /// <summary>
        /// 调度 CCDJob, 返回链式 JobHandle 供下游 ClearSpeedFlags / BVHRefit 消费。
        /// <para>功能: CCD 管线步骤 #10 调度入口 — 检查全局开关 → 调度 CCDJob (IJob)。</para>
        /// <para>前置条件: FinalizePositions (#09) 已完成 (ECS PhysTransform 已更新为帧结束位置),
        /// BodySimSoA 保留帧起始变换, IsSpeedCapped 标志已设置。</para>
        /// <para>后置条件 (Job 内): 命中 TOI 的 bullet body 的 ECS PhysTransform 已回退到碰撞时刻。
        /// IsSpeedCapped 标志保留 (由 SolverPipeline.ClearSpeedFlags 在 CCD 之后清零)。</para>
        /// <para>EnableContinuous == false: 返回上游 dependency 透传 (不截断 JobHandle 链)。</para>
        /// <para>关键安全不变量: 返回的 JobHandle 必须隐式或显式包含上游 dependency,
        /// 保证 Scatter Job 完成后才执行 CCD / 下游步骤。</para>
        /// </summary>
        /// <param name="world">物理世界引用 (需存活至 Complete②)</param>
        /// <param name="dependency">上游依赖句柄 (Zone B solver scatter 完成)</param>
        /// <returns>CCDJob 完成句柄 (或 dependency 透传)</returns>
        public static JobHandle Schedule(ref PhysicsWorld world, JobHandle dependency)
        {
            if (!world.Settings.EnableContinuous)
                return dependency;

            int simCount = world.SolverBodyCount;
            if (simCount <= 0)
                return dependency;

            var job = new CCDJob
            {
                BodySimBlockPtr = (SideStoreBlock*)UnsafeUtility.AddressOf(ref world.BodySimBlock),
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                EntityToSim = world.EntityToSim,
                LocalCenterX = (long*)world.BodyCold.GetArrayRaw(BodyColdFields.LocalCenterX),
                LocalCenterY = (long*)world.BodyCold.GetArrayRaw(BodyColdFields.LocalCenterY),
                BroadPhase = (PerCellBVHArray*)UnsafeUtility.AddressOf(ref world.BroadPhase),
                GatherLookup = (GatherLookup*)UnsafeUtility.AddressOf(ref world.GatherLookupCache),
                DirtyFlags = world.RefitDirtyFlags.Flags,
                DirtyFlagCount = world.RefitDirtyFlags.MaxChunkCount,
                FatAABBMargin = world.Settings.FatAABBMargin,
                SimCount = simCount,
            };

            return job.Schedule(dependency);
        }

        /// <summary>
        /// 收集 bullet + IsFast body 的 SimIndex 列表。
        /// <para>功能: 遍历 BodySimSoA.Flags 和 IsSpeedCapped,
        /// 筛选 PhysBodyFlags.IsBullet 位为 1 或 IsSpeedCapped != 0 的 body。
        /// 结果填入 bulletSimIndices (最多 MaxBulletsPerFrame 个)。</para>
        /// <para>性能: O(SimCount), ~5 cycles/body (分支预测友好, 绝大多数 body 不是 bullet)。</para>
        /// </summary>
        /// <param name="bodySims">BodySimSoA 视图 (只读)</param>
        /// <param name="simCount">有效 body 数 (不含哨兵)</param>
        /// <param name="bulletSimIndices">输出缓冲区 (stackalloc, 容量 = MaxBulletsPerFrame)</param>
        /// <param name="bulletCount">输出: 实际 bullet 数</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void CollectBulletBodies(in BodySimSoA bodySims, int simCount,
            int* bulletSimIndices, ref int bulletCount)
        {
            byte* flags = bodySims.Flags;
            byte* speedCapped = bodySims.IsSpeedCapped;

            for (int simIdx = 1; simIdx <= simCount; simIdx++)
            {
                bool isBullet = (flags[simIdx] & (byte)PhysBodyFlags.IsBullet) != 0;
                bool isFast = speedCapped[simIdx] != 0;

                if (isBullet || isFast)
                {
                    bulletSimIndices[bulletCount++] = simIdx;
                    if (bulletCount >= MaxBulletsPerFrame)
                        break;
                }
            }
        }

        /// <summary>
        /// 处理单个 bullet body 的完整 CCD 逻辑。
        /// <para>功能: 构建 Sweep → 计算轨迹 AABB → BVH 查询候选 →
        /// 遍历 bullet 的所有有效 shape slot × 所有候选 slot 做 TOI → 取全局最小 TOI → 回退。
        /// 跳过条件: (a) 自身; (b) 同为 bullet 的 body (避免双重 CCD);
        /// (c) Sensor shape; (d) 碰撞过滤不通过 (Category/Mask/Group)。</para>
        /// <para>性能: 典型 1 bullet slot × 1-5 候选 × 2000-5000 cycles/TOI = 10000-25000 cycles/bullet。
        /// 多 slot bullet (2-4 slots) 会成倍增加, 但极少见。</para>
        /// </summary>
        internal static void ProcessSingleBullet(
            EntityStore* entityStore, Archetype* archetypes, int* entityToSim,
            PerCellBVHArray* broadPhase, GatherLookup* gatherLookup, FP fatAABBMargin,
            in BodySimSoA bodySims,
            long* localCenterX, long* localCenterY,
            int simIdx, int entityIdx, ref bool anyRollback)
        {
            Sweep bulletSweep = BuildSweep(in bodySims, localCenterX, localCenterY,
                entityStore, archetypes, gatherLookup, simIdx, entityIdx);

            ComputeSweepBoundsQ16(in bulletSweep, entityStore, archetypes, gatherLookup, entityIdx,
                fatAABBMargin,
                out int sweepMinX, out int sweepMinY, out int sweepMaxX, out int sweepMaxY);

            int candidateCount = 0;
            int* candidatePackedIds = stackalloc int[MaxCandidatesPerBullet];

            QueryBroadPhaseCandidates(ref *broadPhase,
                sweepMinX, sweepMinY, sweepMaxX, sweepMaxY,
                entityIdx, candidatePackedIds, ref candidateCount);

            if (candidateCount == 0)
                return;

            EntityInfo* bulletInfo = entityStore->GetInfoUnchecked(entityIdx);
            Archetype* bulletArch = &archetypes[bulletInfo->ArchetypeIndex];

            FP minTOI = FP.One;

            for (int bulletSlot = 0; bulletSlot < Archetype.MaxCompanionSlots; bulletSlot++)
            {
                if (((bulletArch->CompanionSlotMask >> bulletSlot) & 1u) == 0)
                    continue;

                ReadShapeFilter(entityStore, archetypes, entityIdx, bulletSlot,
                    out byte bulletShapeFlags, out uint bulletCat, out uint bulletMask, out short bulletGroup);

                if ((bulletShapeFlags & (byte)ShapeBPFlags.IsSensor) != 0)
                    continue;

                DistanceProxy bulletProxy = MakeProxyForShape(
                    entityStore, archetypes, gatherLookup, entityIdx, bulletSlot);

                for (int c = 0; c < candidateCount; c++)
                {
                    int candPackedId = candidatePackedIds[c];
                    int candEntityIdx = candPackedId & 0x00FFFFFF;
                    int candSlotIdx = (candPackedId >> 24) & 0xFF;

                    if (candEntityIdx == entityIdx) continue;
                    if (candEntityIdx <= 0) continue;

                    int candSimIdx = entityToSim[candEntityIdx];
                    if (candSimIdx > 0)
                    {
                        byte candFlags = bodySims.Flags[candSimIdx];
                        if ((candFlags & (byte)PhysBodyFlags.IsBullet) != 0)
                            continue;
                    }

                    ReadShapeFilter(entityStore, archetypes, candEntityIdx, candSlotIdx,
                        out byte candShapeFlags, out uint candCat, out uint candMask, out short candGroup);

                    if ((candShapeFlags & (byte)ShapeBPFlags.IsSensor) != 0)
                        continue;

                    if (!CollisionFilterFunc.ShouldCollideFull(
                        bulletCat, bulletMask, bulletGroup,
                        candCat, candMask, candGroup))
                        continue;

                    Sweep candSweep = BuildCandidateSweep(in bodySims, localCenterX, localCenterY,
                        entityStore, archetypes, gatherLookup, candEntityIdx, candSimIdx);

                    DistanceProxy candProxy = MakeProxyForShape(
                        entityStore, archetypes, gatherLookup, candEntityIdx, candSlotIdx);

                    TOIInput toiInput;
                    toiInput.ProxyA = bulletProxy;
                    toiInput.ProxyB = candProxy;
                    toiInput.SweepA = bulletSweep;
                    toiInput.SweepB = candSweep;
                    toiInput.TMax = minTOI;

                    TOIOutput toiOutput = DistanceFunc.TimeOfImpact(in toiInput);

                    if (toiOutput.State == TOIState.Hit && toiOutput.T < minTOI)
                    {
                        minTOI = toiOutput.T;
                    }
                }
            }

            if (minTOI < FP.One)
            {
                RollbackBodyToTOI(entityStore, archetypes, gatherLookup, entityIdx, in bulletSweep, minTOI);
                anyRollback = true;
            }
        }

        // ═══════════════════════════════════════════════════════════════════════════
        //  Sweep 构建
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 构建 bullet body 的 Sweep (帧起始 → 帧结束)。
        /// <para>功能: 从 BodySimSoA (帧起始变换) + BodyColdData (LocalCenter) + ECS PhysTransform (帧结束)
        /// 构建 Sweep 数据用于 TOI 计算。</para>
        /// <para>数据来源:
        /// LocalCenter → BodyCold.LocalCenterX/Y (创建时设定, 低频变更);
        /// C1 (帧起始 COM) → BodySimSoA.PosX/Y + Rot(RotC/RotS) * LocalCenter;
        /// Q1 (帧起始旋转) → BodySimSoA.RotC/RotS (Gather 时从 ECS 快照);
        /// C2 (帧结束 COM) → ECS PhysTransform.PosX/Y + Rot * LocalCenter (Scatter 后);
        /// Q2 (帧结束旋转) → ECS PhysTransform.RotC/RotS。</para>
        /// <para>性能: bullet 数 ≤20, 每 body ~10 cycles (Rot*LocalCenter), 可忽略。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Sweep BuildSweep(in BodySimSoA bodySims, long* localCenterX, long* localCenterY,
            EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup,
            int simIdx, int entityIdx)
        {
            FVector2 localCenter = new FVector2(
                FP.FromRaw(localCenterX[entityIdx]),
                FP.FromRaw(localCenterY[entityIdx]));

            Rot q1 = new Rot(
                FP.FromRaw(bodySims.RotC[simIdx]),
                FP.FromRaw(bodySims.RotS[simIdx]));
            FVector2 pos0 = new FVector2(
                FP.FromRaw(bodySims.PosX[simIdx]),
                FP.FromRaw(bodySims.PosY[simIdx]));
            FVector2 c1 = B2Math.Add(pos0, B2Math.RotateVector(q1, localCenter));

            ReadTransformFromEntity(entityStore, archetypes, gatherLookup, entityIdx,
                out long rawPosX, out long rawPosY, out long rawRotC, out long rawRotS);
            Rot q2 = new Rot(FP.FromRaw(rawRotC), FP.FromRaw(rawRotS));
            FVector2 pos1 = new FVector2(FP.FromRaw(rawPosX), FP.FromRaw(rawPosY));
            FVector2 c2 = B2Math.Add(pos1, B2Math.RotateVector(q2, localCenter));

            return new Sweep
            {
                LocalCenter = localCenter,
                C1 = c1, C2 = c2,
                Q1 = q1, Q2 = q2,
            };
        }

        /// <summary>
        /// 构建候选 body 的 Sweep。
        /// <para>功能: Static body (candSimIdx ≤ 0) → C1=C2=当前位置, Q1=Q2=当前旋转 (不动);
        /// Dynamic (非 bullet) → 帧起始(BodySimSoA)→帧结束(ECS PhysTransform) 完整 Sweep;
        /// Sleeping body → BodySimSoA 位置 ≈ 当前位置 (无位移)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Sweep BuildCandidateSweep(in BodySimSoA bodySims, long* localCenterX, long* localCenterY,
            EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup,
            int candEntityIdx, int candSimIdx)
        {
            FVector2 localCenter = new FVector2(
                FP.FromRaw(localCenterX[candEntityIdx]),
                FP.FromRaw(localCenterY[candEntityIdx]));

            ReadTransformFromEntity(entityStore, archetypes, gatherLookup, candEntityIdx,
                out long rawPosX, out long rawPosY, out long rawRotC, out long rawRotS);
            Rot qCurrent = new Rot(FP.FromRaw(rawRotC), FP.FromRaw(rawRotS));
            FVector2 posCurrent = new FVector2(FP.FromRaw(rawPosX), FP.FromRaw(rawPosY));
            FVector2 cCurrent = B2Math.Add(posCurrent, B2Math.RotateVector(qCurrent, localCenter));

            if (candSimIdx <= 0)
            {
                return new Sweep
                {
                    LocalCenter = localCenter,
                    C1 = cCurrent, C2 = cCurrent,
                    Q1 = qCurrent, Q2 = qCurrent,
                };
            }

            Rot q0 = new Rot(
                FP.FromRaw(bodySims.RotC[candSimIdx]),
                FP.FromRaw(bodySims.RotS[candSimIdx]));
            FVector2 pos0 = new FVector2(
                FP.FromRaw(bodySims.PosX[candSimIdx]),
                FP.FromRaw(bodySims.PosY[candSimIdx]));
            FVector2 c0 = B2Math.Add(pos0, B2Math.RotateVector(q0, localCenter));

            return new Sweep
            {
                LocalCenter = localCenter,
                C1 = c0, C2 = cCurrent,
                Q1 = q0, Q2 = qCurrent,
            };
        }

        // ═══════════════════════════════════════════════════════════════════════════
        //  AABB 计算
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 计算 Sweep 轨迹的包围 AABB (Q16.16 格式, 用于 BroadPhase 查询)。
        /// <para>功能: Union(质心 at t=0, 质心 at t=1) 加 body HalfExtent + FatAABBMargin 膨胀。
        /// 使用 PhysBodyState.HalfW/HalfH 作为包围半径。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ComputeSweepBoundsQ16(in Sweep sweep,
            EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup, int entityIdx, FP margin,
            out int minX, out int minY, out int maxX, out int maxY)
        {
            ReadBodyHalfExtent(entityStore, archetypes, gatherLookup, entityIdx, out FP halfW, out FP halfH);

            FP extX = halfW + margin;
            FP extY = halfH + margin;

            FP aMinX = FP.Min(sweep.C1.X, sweep.C2.X) - extX;
            FP aMinY = FP.Min(sweep.C1.Y, sweep.C2.Y) - extY;
            FP aMaxX = FP.Max(sweep.C1.X, sweep.C2.X) + extX;
            FP aMaxY = FP.Max(sweep.C1.Y, sweep.C2.Y) + extY;

            minX = (int)(aMinX.RawValue >> 16);
            minY = (int)(aMinY.RawValue >> 16);
            maxX = (int)(aMaxX.RawValue >> 16);
            maxY = (int)(aMaxY.RawValue >> 16);
        }

        // ═══════════════════════════════════════════════════════════════════════════
        //  BroadPhase 查询
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 在 BroadPhase 中查询与 sweep AABB 重叠的候选 proxy, 解包为 PackedShapeId 并去重。
        /// <para>功能: 遍历 sweep AABB 覆盖的 Grid Cell, 对每个 Cell 的 DynamicTree + StaticTree
        /// 执行 QueryAll 获取重叠叶节点, 从 Node.ProxyData 解包完整 PackedShapeId (EntityIndex(24) | SlotIndex(8))。
        /// 以 PackedShapeId 级别去重 (同一 entity 不同 slot 视为不同碰撞形状)。
        /// 线性去重 (候选数 ≤64, 性能开销 O(n²) 可忽略)。</para>
        /// </summary>
        private static void QueryBroadPhaseCandidates(ref PerCellBVHArray broadPhase,
            int sweepMinX, int sweepMinY, int sweepMaxX, int sweepMaxY,
            int bulletEntityIdx, int* candidatePackedIds, ref int candidateCount)
        {
            int gridW = broadPhase.GridW;
            int gridH = broadPhase.GridH;
            int cellSizeInv = broadPhase.CellSizeInv_Q16;

            int cellMinCol = Math.Max(0, (int)((long)sweepMinX * cellSizeInv >> 32));
            int cellMinRow = Math.Max(0, (int)((long)sweepMinY * cellSizeInv >> 32));
            int cellMaxCol = Math.Min(gridW - 1, (int)((long)sweepMaxX * cellSizeInv >> 32));
            int cellMaxRow = Math.Min(gridH - 1, (int)((long)sweepMaxY * cellSizeInv >> 32));

            int* rawNodeIds = stackalloc int[MaxCandidatesPerBullet];

            for (int row = cellMinRow; row <= cellMaxRow && candidateCount < MaxCandidatesPerBullet; row++)
            {
                for (int col = cellMinCol; col <= cellMaxCol && candidateCount < MaxCandidatesPerBullet; col++)
                {
                    int cellIdx = row * gridW + col;

                    int rawCount = 0;
                    broadPhase.DynamicTrees[cellIdx].QueryAll(
                        sweepMinX, sweepMinY, sweepMaxX, sweepMaxY,
                        rawNodeIds, ref rawCount, MaxCandidatesPerBullet);

                    ExtractUniqueShapes(broadPhase.DynamicTrees[cellIdx].Nodes,
                        rawNodeIds, rawCount, bulletEntityIdx,
                        candidatePackedIds, ref candidateCount);

                    rawCount = 0;
                    broadPhase.StaticTrees[cellIdx].QueryAll(
                        sweepMinX, sweepMinY, sweepMaxX, sweepMaxY,
                        rawNodeIds, ref rawCount, MaxCandidatesPerBullet);

                    ExtractUniqueShapes(broadPhase.StaticTrees[cellIdx].Nodes,
                        rawNodeIds, rawCount, bulletEntityIdx,
                        candidatePackedIds, ref candidateCount);
                }
            }
        }

        /// <summary>
        /// 从 BVH 查询返回的 nodeId 列表中解包 PackedShapeId 并去重。
        /// <para>功能: 从 Node.ProxyData 低 32 位取 PackedShapeId (EntityIndex(24) | SlotIndex(8))。
        /// 排除 bulletEntityIdx 对应的全部 slot。以完整 PackedShapeId 去重, 保留 slot 信息,
        /// 确保多 shape body 的每个 slot 独立参与 TOI 计算。
        /// 线性扫描 candidatePackedIds 去重 (候选数 ≤64)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ExtractUniqueShapes(BVHNode* nodes,
            int* rawNodeIds, int rawCount, int bulletEntityIdx,
            int* candidatePackedIds, ref int candidateCount)
        {
            for (int i = 0; i < rawCount && candidateCount < MaxCandidatesPerBullet; i++)
            {
                int nodeId = rawNodeIds[i];
                long proxyData = nodes[nodeId].ProxyData;
                int packedShapeId = (int)(proxyData & 0xFFFFFFFF);
                int entityIdx = packedShapeId & 0x00FFFFFF;

                if (entityIdx == bulletEntityIdx || entityIdx <= 0)
                    continue;

                bool isDuplicate = false;
                for (int j = 0; j < candidateCount; j++)
                {
                    if (candidatePackedIds[j] == packedShapeId)
                    {
                        isDuplicate = true;
                        break;
                    }
                }

                if (!isDuplicate)
                {
                    candidatePackedIds[candidateCount++] = packedShapeId;
                }
            }
        }

        // ═══════════════════════════════════════════════════════════════════════════
        //  DistanceProxy 构建
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 为 body 的指定 shape slot 构建 GJK DistanceProxy。
        /// <para>功能: 通过 slotIndex 访问正确的 Companion 层 (GetCompanionSlot(slotIndex)),
        /// 读取该 slot 的 ShapeBP.ShapeType, 再通过 GatherLookup 定位 InChunk Geo 组件,
        /// 使用 arch->GetComponentOffset(geoBi) 按 AoS 布局读取几何数据构建 proxy。
        /// 保留 slot 信息确保多 shape body 不会漏判碰撞。</para>
        /// <para>性能: 每 bullet × 1 次 + 每候选 × 1 次, 总计 ≤84 次, 可接受。</para>
        /// </summary>
        /// <param name="entityStore">EntityStore 指针</param>
        /// <param name="archetypes">Archetype 数组指针</param>
        /// <param name="lookup">GatherLookup 指针 (GeoBitIndices + GeoSizes)</param>
        /// <param name="entityIdx">Entity 索引</param>
        /// <param name="slotIndex">Shape Slot 索引 (从 PackedShapeId 高 8 位解包)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static DistanceProxy MakeProxyForShape(
            EntityStore* entityStore, Archetype* archetypes,
            GatherLookup* lookup, int entityIdx, int slotIndex)
        {
            EntityInfo* info = entityStore->GetInfoUnchecked(entityIdx);
            Archetype* arch = &archetypes[info->ArchetypeIndex];
            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            int row = info->RowInChunk;

            byte* companion = chunk.GetCompanionSlot(slotIndex);
            if (companion == null)
                return DistanceFunc.MakeProxy(FVector2.Zero, FP.Zero);

            ShapeBP* bpArr = (ShapeBP*)(companion + arch->CompanionLayouts[0].Offset);
            byte shapeType = bpArr[row].ShapeType;

            int geoBitIndex = lookup->GeoBitIndices[shapeType * 4 + slotIndex];
            if (geoBitIndex < 0)
                return DistanceFunc.MakeProxy(FVector2.Zero, FP.Zero);

            int geoOffset = arch->GetComponentOffset(geoBitIndex);
            if (geoOffset < 0)
                return DistanceFunc.MakeProxy(FVector2.Zero, FP.Zero);

            int geoSize = lookup->GeoSizes[shapeType];
            byte* geoData = chunk.Buffer + geoOffset + row * geoSize;

            switch (shapeType)
            {
                case (byte)ShapeType.Circle:
                    return BuildCircleProxyFromGeo(geoData);

                case (byte)ShapeType.Capsule:
                    return BuildCapsuleProxyFromGeo(geoData);

                case (byte)ShapeType.Segment:
                    return BuildSegmentProxyFromGeo(geoData);

                case (byte)ShapeType.Polygon:
                    return BuildPolygonProxyFromGeo(geoData);

                case (byte)ShapeType.ChainSegment:
                    return BuildChainSegProxyFromGeo(geoData);

                default:
                    return DistanceFunc.MakeProxy(FVector2.Zero, FP.Zero);
            }
        }

        /// <summary>
        /// 从 CircleGeo AoS 数据构建 DistanceProxy。
        /// <para>功能: CircleGeo_N 布局 (32B AoS): CenterX(8) + CenterY(8) + Radius(8) + RadiusSq(8)。
        /// 取 Center + Radius 构建单顶点 proxy。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static DistanceProxy BuildCircleProxyFromGeo(byte* geoData)
        {
            long* longs = (long*)geoData;
            FVector2 center = new FVector2(FP.FromRaw(longs[0]), FP.FromRaw(longs[1]));
            FP radius = FP.FromRaw(longs[2]);
            return DistanceFunc.MakeProxy(center, radius);
        }

        /// <summary>
        /// 从 CapsuleGeo AoS 数据构建 DistanceProxy。
        /// <para>功能: CapsuleGeo_N 布局 (64B AoS): C1X(8) + C1Y(8) + C2X(8) + C2Y(8) + Radius(8) + 预计算...。
        /// 取 C1, C2, Radius 构建 2 顶点 proxy。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static DistanceProxy BuildCapsuleProxyFromGeo(byte* geoData)
        {
            long* longs = (long*)geoData;
            FVector2 c1 = new FVector2(FP.FromRaw(longs[0]), FP.FromRaw(longs[1]));
            FVector2 c2 = new FVector2(FP.FromRaw(longs[2]), FP.FromRaw(longs[3]));
            FP radius = FP.FromRaw(longs[4]);
            FixedArray8<FVector2> verts = default;
            verts[0] = c1;
            verts[1] = c2;
            return DistanceFunc.MakeProxy(in verts, 2, radius);
        }

        /// <summary>
        /// 从 SegmentGeo AoS 数据构建 DistanceProxy。
        /// <para>功能: SegmentGeo_N 布局 (32B AoS): Point1X(8) + Point1Y(8) + Point2X(8) + Point2Y(8)。
        /// 线段视为零半径的 2 顶点 proxy。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static DistanceProxy BuildSegmentProxyFromGeo(byte* geoData)
        {
            long* longs = (long*)geoData;
            FVector2 p1 = new FVector2(FP.FromRaw(longs[0]), FP.FromRaw(longs[1]));
            FVector2 p2 = new FVector2(FP.FromRaw(longs[2]), FP.FromRaw(longs[3]));
            FixedArray8<FVector2> verts = default;
            verts[0] = p1;
            verts[1] = p2;
            return DistanceFunc.MakeProxy(in verts, 2, FP.Zero);
        }

        /// <summary>
        /// 从 ChainSegGeo AoS 数据构建 DistanceProxy。
        /// <para>功能: ChainSegGeo_N 布局 (96B AoS):
        ///   Ghost1X(8) + Ghost1Y(8) + Point1X(8) + Point1Y(8) + Point2X(8) + Point2Y(8) + Ghost2X(8) + Ghost2Y(8) + ...
        /// CCD 仅使用 Point1 和 Point2 (偏移 16-48) 构建零半径 2 顶点 proxy。
        /// Ghost 顶点用于平滑法线计算, 不影响 TOI 几何。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static DistanceProxy BuildChainSegProxyFromGeo(byte* geoData)
        {
            long* longs = (long*)geoData;
            FVector2 p1 = new FVector2(FP.FromRaw(longs[2]), FP.FromRaw(longs[3]));
            FVector2 p2 = new FVector2(FP.FromRaw(longs[4]), FP.FromRaw(longs[5]));
            FixedArray8<FVector2> verts = default;
            verts[0] = p1;
            verts[1] = p2;
            return DistanceFunc.MakeProxy(in verts, 2, FP.Zero);
        }

        /// <summary>
        /// 从 PolygonGeo AoS 数据构建 DistanceProxy。
        /// <para>功能: PolygonGeo_N 布局 (288B AoS):
        ///   [0:127]   Vertices — 8 × FVector2 (逆时针序, 128B)
        ///   [128:255] Normals — 8 × FVector2 (外向边法线, 128B)
        ///   [256:263] CentroidX (long, Q31.32)
        ///   [264:271] CentroidY (long, Q31.32)
        ///   [272:279] Radius (long, Q31.32, 圆角半径)
        ///   [280:283] Count (int, 实际顶点数 [3,8])
        ///   [284:287] Pad (int)
        /// 取 Count 个顶点 + Radius 构建 N 顶点 proxy。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static DistanceProxy BuildPolygonProxyFromGeo(byte* geoData)
        {
            int count = *(int*)(geoData + 280);
            if (count <= 0 || count > PhysicsConstants.MaxPolygonVertices)
                return DistanceFunc.MakeProxy(FVector2.Zero, FP.Zero);

            FP radius = FP.FromRaw(*(long*)(geoData + 272));

            FixedArray8<FVector2> verts = default;
            long* vertBase = (long*)geoData;
            for (int v = 0; v < count; v++)
            {
                verts[v] = new FVector2(
                    FP.FromRaw(vertBase[v * 2]),
                    FP.FromRaw(vertBase[v * 2 + 1]));
            }

            return DistanceFunc.MakeProxy(in verts, count, radius);
        }

        // ═══════════════════════════════════════════════════════════════════════════
        //  ECS 数据访问 (Transform / HalfExtent 读写)
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 从 ECS PhysTransform 组件读取 body 的当前世界变换 (raw long 值)。
        /// <para>功能: 通过 ECS 定位路径 EntityStore → Archetype → Chunk → SoA 列,
        /// 使用 GetComponentLocalIndex + FieldStartIndices + FieldOffsets 模式读取
        /// PhysTransform 的 PosX/PosY/RotC/RotS (4 × long, Q31.32)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ReadTransformFromEntity(EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup,
            int entityIdx, out long posX, out long posY, out long rotC, out long rotS)
        {
            EntityInfo* info = entityStore->GetInfoUnchecked(entityIdx);
            Archetype* arch = &archetypes[info->ArchetypeIndex];
            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            int row = info->RowInChunk;

            int xfLocal = arch->GetComponentLocalIndex(gatherLookup->TransformBitIndex);
            int xfField = arch->FieldStartIndices[xfLocal];
            long* colPosX = (long*)(chunk.Buffer + arch->FieldOffsets[xfField + 0]);
            long* colPosY = (long*)(chunk.Buffer + arch->FieldOffsets[xfField + 1]);
            long* colRotC = (long*)(chunk.Buffer + arch->FieldOffsets[xfField + 2]);
            long* colRotS = (long*)(chunk.Buffer + arch->FieldOffsets[xfField + 3]);

            posX = colPosX[row];
            posY = colPosY[row];
            rotC = colRotC[row];
            rotS = colRotS[row];
        }

        /// <summary>
        /// 写回 body 的 ECS PhysTransform (回退到 TOI 时刻)。
        /// <para>功能: 定位 PhysTransform SoA 列, 直接写入 4 个 long 值 (PosX/PosY/RotC/RotS)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void WriteTransformToEntity(EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup,
            int entityIdx, long posX, long posY, long rotC, long rotS)
        {
            EntityInfo* info = entityStore->GetInfoUnchecked(entityIdx);
            Archetype* arch = &archetypes[info->ArchetypeIndex];
            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            int row = info->RowInChunk;

            int xfLocal = arch->GetComponentLocalIndex(gatherLookup->TransformBitIndex);
            int xfField = arch->FieldStartIndices[xfLocal];
            long* colPosX = (long*)(chunk.Buffer + arch->FieldOffsets[xfField + 0]);
            long* colPosY = (long*)(chunk.Buffer + arch->FieldOffsets[xfField + 1]);
            long* colRotC = (long*)(chunk.Buffer + arch->FieldOffsets[xfField + 2]);
            long* colRotS = (long*)(chunk.Buffer + arch->FieldOffsets[xfField + 3]);

            colPosX[row] = posX;
            colPosY[row] = posY;
            colRotC[row] = rotC;
            colRotS[row] = rotS;
        }

        /// <summary>
        /// 读取 body 的 AABB 半范围 (PhysBodyState 组件)。
        /// <para>功能: PhysBodyState 是 AoS 32B 结构体, 使用 ComponentOffsets (非 FieldOffsets)。
        /// 直接按 AoS 偏移读取 HalfW (offset 0, long) 和 HalfH (offset 8, long)。
        /// 用于 CCD sweep AABB 的膨胀半径计算。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ReadBodyHalfExtent(EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup,
            int entityIdx, out FP halfW, out FP halfH)
        {
            EntityInfo* info = entityStore->GetInfoUnchecked(entityIdx);
            Archetype* arch = &archetypes[info->ArchetypeIndex];
            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            int row = info->RowInChunk;

            int bsLocal = arch->GetComponentLocalIndex(gatherLookup->BodyStateBitIndex);
            PhysBodyState* bodyStateArr = (PhysBodyState*)(chunk.Buffer + arch->ComponentOffsets[bsLocal]);

            halfW = FP.FromRaw(bodyStateArr[row].HalfW);
            halfH = FP.FromRaw(bodyStateArr[row].HalfH);
        }

        /// <summary>
        /// 读取指定 shape slot 的碰撞过滤参数和标志位。
        /// <para>功能: 从 Companion Chunk 的 ShapeBP 数组中读取 Flags / CategoryBits / MaskBits / GroupIndex,
        /// 用于 CCD 候选过滤 — 排除 Sensor shape 和碰撞过滤规则不匹配的 shape 对。
        /// 与 NarrowPhase Phase B Gather 中的 filter 读取逻辑一致。</para>
        /// </summary>
        /// <param name="entityStore">EntityStore 指针</param>
        /// <param name="archetypes">Archetype 数组指针</param>
        /// <param name="entityIdx">Entity 索引</param>
        /// <param name="slotIndex">Shape Slot 索引 (对应 Companion Slot)</param>
        /// <param name="shapeFlags">输出: ShapeBPFlags (IsSensor / ContactEvents / ...)</param>
        /// <param name="categoryBits">输出: 碰撞类别位 (32 层)</param>
        /// <param name="maskBits">输出: 碰撞掩码位 (32 层)</param>
        /// <param name="groupIndex">输出: 碰撞组索引 (正=同组必碰, 负=同组互斥)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ReadShapeFilter(EntityStore* entityStore, Archetype* archetypes,
            int entityIdx, int slotIndex,
            out byte shapeFlags, out uint categoryBits, out uint maskBits, out short groupIndex)
        {
            EntityInfo* info = entityStore->GetInfoUnchecked(entityIdx);
            Archetype* arch = &archetypes[info->ArchetypeIndex];
            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            int row = info->RowInChunk;

            byte* companion = chunk.GetCompanionSlot(slotIndex);
            if (companion == null)
            {
                shapeFlags = 0;
                categoryBits = 0x0001u;
                maskBits = uint.MaxValue;
                groupIndex = 0;
                return;
            }

            ShapeBP* bpArr = (ShapeBP*)(companion + arch->CompanionLayouts[0].Offset);
            ShapeBP bp = bpArr[row];

            shapeFlags = bp.Flags;
            categoryBits = bp.CategoryBits;
            maskBits = bp.MaskBits;
            groupIndex = bp.GroupIndex;
        }

        // ═══════════════════════════════════════════════════════════════════════════
        //  回退 + 标记
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 将 bullet body 回退到 TOI 时刻的世界变换。
        /// <para>功能: 调用 DistanceFunc.GetSweepTransform 在 t* 时刻插值位姿,
        /// 然后通过 WriteTransformToEntity 写回 ECS PhysTransform。</para>
        /// <para>策略 A (Box2D v3 风格): 仅回退位置, 不修改速度。
        /// 下帧 BroadPhase + NarrowPhase + Solver 自然处理该碰撞。
        /// 优点: 简单, 不破坏 TGS 求解一致性;
        /// 缺点: TOI 点可能有微小穿透 (下帧 Solver 修正)。</para>
        /// </summary>
        /// <param name="entityStore">EntityStore 指针</param>
        /// <param name="archetypes">Archetype 数组指针</param>
        /// <param name="entityIdx">bullet body 的 EntityIndex</param>
        /// <param name="sweep">bullet 的 Sweep 数据</param>
        /// <param name="toi">首次碰撞的归一化时刻 [0, 1)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void RollbackBodyToTOI(EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup,
            int entityIdx, in Sweep sweep, FP toi)
        {
            Transform xf = DistanceFunc.GetSweepTransform(in sweep, toi);

            WriteTransformToEntity(entityStore, archetypes, gatherLookup, entityIdx,
                xf.P.X.RawValue, xf.P.Y.RawValue, xf.Q.C.RawValue, xf.Q.S.RawValue);
        }

        // CCD 回退后的 dirty 标记策略:
        // GlobalChunkIndex 在 BVHRefitSystem Phase R1 收集 entries 时才动态分配 (按 slot → arch → chunk
        // 遍历顺序递增), CCD/Scatter 无法预知具体索引值。
        // 因此采用全局置脏策略: 若任何 bullet 发生 TOI 回退, Execute 结束时将
        // ChunkRefitDirtyFlagsBuffer.Flags 全部置 1。
        // 代价: Phase R1 不能跳过任何 chunk, 需全量检查 (~256 chunks × O(1) check)。
        // 由于 CCD 回退是低频事件 (大多数帧 0 bullet 命中), 该代价可接受。
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ CCDJob — #10 IJob (链式调度, 单线程确定性)                          ║
    // ║ 计划: impl-m07 — M07 CCD/TOI                                       ║
    // ║ 文档: Docs/Modules/M07/CCDPipeline.md §2                           ║
    // ║       PhysicsSystemGroup.md §4: CCDJob : IJob, 单线程              ║
    // ║ 功能: 收集 bullet → 逐 bullet BVH 查询 → TOI → 回退位置          ║
    // ║ 依赖: scatterHandle → Schedule(scatterHandle) → ccdHandle          ║
    // ║       → ClearSpeedFlags → BVHRefit → Sleep → Fork → Complete()②   ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 管线步骤 #10 CCD IJob。链式消费 scatterHandle, 避免额外 Complete 同步点。
    /// <para>收集 bullet/fast body → 逐 bullet 处理: Sweep → BVH 查询 → TOI → 回退。</para>
    /// <para>单线程 IJob: bullet 之间可能共享候选 body, 顺序处理保证确定性。</para>
    /// <para>CCD 回退后对 ChunkRefitDirtyFlags 全量置脏 (低频事件, 代价可接受)。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct CCDJob : IJob
    {
        /// <summary>PhysicsWorld 指针 (访问 BroadPhase/EntityStore/BodyCold/RefitDirtyFlags 等)</summary>
        [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;
        [NativeDisableUnsafePtrRestriction] public Archetype* Archetypes;
        [NativeDisableUnsafePtrRestriction] public int* EntityToSim;
        [NativeDisableUnsafePtrRestriction] public long* LocalCenterX;
        [NativeDisableUnsafePtrRestriction] public long* LocalCenterY;
        [NativeDisableUnsafePtrRestriction] public PerCellBVHArray* BroadPhase;
        [NativeDisableUnsafePtrRestriction] public GatherLookup* GatherLookup;
        [NativeDisableUnsafePtrRestriction] public int* DirtyFlags;
        public int DirtyFlagCount;
        public FP FatAABBMargin;

        /// <summary>BodySimBlock SideStoreBlock 指针 (构建 BodySimSoA 视图, 读取帧起始变换)</summary>
        [NativeDisableUnsafePtrRestriction] public SideStoreBlock* BodySimBlockPtr;

        /// <summary>有效 body 数 (不含哨兵), 从 PhysicsWorld.SolverBodyCount 获取</summary>
        public int SimCount;

        /// <summary>
        /// 执行 CCD: 收集 bullet → 逐 bullet Sweep→BVH→TOI→回退 → dirty 标记。
        /// <para>功能: M07 管线步骤 #10 核心逻辑。</para>
        /// <para>若无 bullet body 或无 TOI 命中, 提前返回 (零开销)。</para>
        /// <para>TOI 回退后全量 ChunkRefitDirtyFlags 置脏, 确保 BVHRefit Phase R1 全检查。</para>
        /// </summary>
        public void Execute()
        {
            BodySimSoA bodySims = BodySimSoA.FromBlock(ref *BodySimBlockPtr);
            bodySims.Count = SimCount;

            int bulletCount = 0;
            int* bulletSimIndices = stackalloc int[CCDSystem.MaxBulletsPerFrame];

            CCDSystem.CollectBulletBodies(in bodySims, SimCount, bulletSimIndices, ref bulletCount);

            if (bulletCount == 0)
                return;

            bool anyRollback = false;

            for (int i = 0; i < bulletCount; i++)
            {
                int simIdx = bulletSimIndices[i];
                int entityIdx = bodySims.SimToEntity[simIdx];
                if (entityIdx <= 0) continue;

                CCDSystem.ProcessSingleBullet(
                    EntityStore, Archetypes, EntityToSim, BroadPhase, GatherLookup, FatAABBMargin,
                    in bodySims, LocalCenterX, LocalCenterY, simIdx, entityIdx, ref anyRollback);
            }

            if (anyRollback)
            {
                for (int i = 0; i < DirtyFlagCount; i++)
                    DirtyFlags[i] = 1;
            }
        }
    }
}
