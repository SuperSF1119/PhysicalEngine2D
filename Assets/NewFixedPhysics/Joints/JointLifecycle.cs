// ═══════════════════════════════════════════════════════════════════════════════
// JointLifecycle.cs
// 计划归属: impl-m05 — M05 关节约束 (创建/销毁 + Island 归属)
// 计划文件: c:\Users\Administrator\.cursor\plans\ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/JointStore.md §Allocate / IslandStore.md §LinkJoint
// 功能概述: 七种关节 CreateDesc + Create*Joint + DestroyJoint; Global+Pool 双分配、
//          Island 链表、Body 边链表、NoCollide、JointHandle Revision。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Collections.LowLevel.Unsafe;
using CustomECS;

namespace CustomECS.Physics
{
    /// <summary>
    /// 距离关节创建参数 (局部锚点为 body 空间, 相对 body 原点)。
    /// <para>功能: <see cref="JointLifecycle.CreateDistanceJoint"/> 输入。</para>
    /// </summary>
    public struct DistanceJointCreateDesc
    {
        /// <summary>刚体 A 句柄。</summary>
        public BodyHandle BodyA;
        /// <summary>刚体 B 句柄。</summary>
        public BodyHandle BodyB;
        /// <summary>锚点 A 局部 X (Q31.32)。</summary>
        public FP LocalAnchorAx;
        /// <summary>锚点 A 局部 Y。</summary>
        public FP LocalAnchorAy;
        /// <summary>锚点 B 局部 X。</summary>
        public FP LocalAnchorBx;
        /// <summary>锚点 B 局部 Y。</summary>
        public FP LocalAnchorBy;
        /// <summary>目标/静长弧长 (Q31.32); 弹簧时为平衡长度。</summary>
        public FP Length;
        /// <summary>为 true 时启用 <see cref="MinLength"/>/<see cref="MaxLength"/> 不等式极限。</summary>
        public bool EnableLimit;
        /// <summary>距离下限 (需 ≤ <see cref="MaxLength"/> 当启用极限)。</summary>
        public FP MinLength;
        /// <summary>距离上限。</summary>
        public FP MaxLength;
        /// <summary>为 true 时沿轴使用 Hertz/DampingRatio 软约束 (隐式弹簧-阻尼)。</summary>
        public bool EnableSpring;
        /// <summary>弹簧频率 Hz (仅 <see cref="EnableSpring"/> 时; 0 则退化为刚性)。</summary>
        public FP Hertz;
        /// <summary>阻尼比 (通常 0.5~1)。</summary>
        public FP DampingRatio;
        /// <summary>是否允许连体碰撞 (false 时写入 NoCollideBodyIds)。</summary>
        public bool CollideConnected;
    }

    /// <summary>
    /// 铰链关节创建参数: 锁定相对转角为创建时的 <see cref="FMath.RelativeAngle"/> (若 <see cref="LockCurrentAngle"/> 为 true 则忽略 <see cref="ReferenceAngle"/>)。
    /// <para>功能: <see cref="JointLifecycle.CreateRevoluteJoint"/>。</para>
    /// </summary>
    public struct RevoluteJointCreateDesc
    {
        public BodyHandle BodyA;
        public BodyHandle BodyB;
        public FP LocalAnchorAx;
        public FP LocalAnchorAy;
        public FP LocalAnchorBx;
        public FP LocalAnchorBy;
        /// <summary>手动指定参考相对角 (弧度)。</summary>
        public FP ReferenceAngle;
        /// <summary>true 时从当前姿态读取参考角, 忽略 ReferenceAngle。</summary>
        public bool LockCurrentAngle;
        /// <summary>启用角度限制。</summary>
        public bool EnableLimit;
        /// <summary>角度下限 (弧度, 需 ≤ UpperAngle)。</summary>
        public FP LowerAngle;
        /// <summary>角度上限 (弧度)。</summary>
        public FP UpperAngle;
        /// <summary>启用角速度马达。</summary>
        public bool EnableMotor;
        /// <summary>马达目标角速度 (rad/s)。</summary>
        public FP MotorSpeed;
        /// <summary>马达最大扭矩 (N·m)。</summary>
        public FP MaxMotorTorque;
        /// <summary>启用角弹簧 (Hertz/DampingRatio 柔性角约束)。</summary>
        public bool EnableSpring;
        /// <summary>角弹簧频率 (Hz, 0 表示刚性)。</summary>
        public FP Hertz;
        /// <summary>角弹簧阻尼比 (通常 0.5~1)。</summary>
        public FP DampingRatio;
        public bool CollideConnected;
    }

    /// <summary>
    /// 棱柱关节: 滑动轴在 BodyA 局部空间单位向量 (不必预先归一化, 创建时归一化)。
    /// <para>功能: <see cref="JointLifecycle.CreatePrismaticJoint"/>。</para>
    /// </summary>
    public struct PrismaticJointCreateDesc
    {
        public BodyHandle BodyA;
        public BodyHandle BodyB;
        /// <summary>BodyA 局部空间的滑动轴方向 (创建时归一化)。</summary>
        public FP LocalAxisX;
        /// <summary>BodyA 局部空间的滑动轴方向 Y。</summary>
        public FP LocalAxisY;
        public FP LocalAnchorAx;
        public FP LocalAnchorAy;
        public FP LocalAnchorBx;
        public FP LocalAnchorBy;
        /// <summary>手动指定参考角 (弧度); 若 LockCurrentAngle 为 true 则忽略。</summary>
        public FP ReferenceAngle;
        /// <summary>true 时从当前姿态计算参考角。</summary>
        public bool LockCurrentAngle;
        /// <summary>启用轴向平移限制。</summary>
        public bool EnableLimit;
        /// <summary>平移下限 (沿轴正方向的负偏移)。</summary>
        public FP LowerTranslation;
        /// <summary>平移上限。</summary>
        public FP UpperTranslation;
        /// <summary>启用轴向马达。</summary>
        public bool EnableMotor;
        /// <summary>马达目标速度 (m/s, 沿轴)。</summary>
        public FP MotorSpeed;
        /// <summary>马达最大力 (N)。</summary>
        public FP MaxMotorForce;
        /// <summary>启用轴向弹簧。</summary>
        public bool EnableSpring;
        /// <summary>轴向弹簧频率 (Hz, 0 表示刚性)。</summary>
        public FP Hertz;
        /// <summary>轴向弹簧阻尼比。</summary>
        public FP DampingRatio;
        public bool CollideConnected;
    }

    /// <summary>
    /// 焊接关节: 创建时抓取当前相对位姿为参考 (锚点 + 质心修正后世界点)。
    /// <para>功能: <see cref="JointLifecycle.CreateWeldJoint"/>。</para>
    /// </summary>
    public struct WeldJointCreateDesc
    {
        public BodyHandle BodyA;
        public BodyHandle BodyB;
        public FP LocalAnchorAx;
        public FP LocalAnchorAy;
        public FP LocalAnchorBx;
        public FP LocalAnchorBy;
        /// <summary>线性柔性频率 (Hz, 0 表示刚性焊接)。</summary>
        public FP LinearHertz;
        /// <summary>线性柔性阻尼比。</summary>
        public FP LinearDampingRatio;
        /// <summary>角度柔性频率 (Hz, 0 表示刚性角锁)。</summary>
        public FP AngularHertz;
        /// <summary>角度柔性阻尼比。</summary>
        public FP AngularDampingRatio;
        public bool CollideConnected;
    }

    /// <summary>
    /// 车轮关节: 悬架轴 (BodyA 局部) + 锚点; 横向线约束 + 可选弹簧/马达/限制。
    /// <para>功能: <see cref="JointLifecycle.CreateWheelJoint"/>。</para>
    /// </summary>
    public struct WheelJointCreateDesc
    {
        public BodyHandle BodyA;
        public BodyHandle BodyB;
        /// <summary>BodyA 局部悬架轴方向 (创建时归一化)。</summary>
        public FP LocalSuspensionAxisX;
        /// <summary>BodyA 局部悬架轴方向 Y。</summary>
        public FP LocalSuspensionAxisY;
        public FP LocalAnchorAx;
        public FP LocalAnchorAy;
        public FP LocalAnchorBx;
        public FP LocalAnchorBy;
        /// <summary>启用悬架弹簧。</summary>
        public bool EnableSpring;
        /// <summary>悬架弹簧频率 (Hz)。</summary>
        public FP Hertz;
        /// <summary>悬架弹簧阻尼比。</summary>
        public FP DampingRatio;
        /// <summary>启用轴向平移限制。</summary>
        public bool EnableLimit;
        /// <summary>沿轴平移下限。</summary>
        public FP LowerTranslation;
        /// <summary>沿轴平移上限。</summary>
        public FP UpperTranslation;
        /// <summary>启用旋转马达。</summary>
        public bool EnableMotor;
        /// <summary>马达目标角速度 (rad/s)。</summary>
        public FP MotorSpeed;
        /// <summary>马达最大扭矩 (N·m)。</summary>
        public FP MaxMotorTorque;
        public bool CollideConnected;
    }

    /// <summary>
    /// 马达关节: 驱动 BodyB 相对于 BodyA 到达指定线性/角度偏移, 带力/扭矩限制。
    /// <para>功能: <see cref="JointLifecycle.CreateMotorJoint"/>。</para>
    /// </summary>
    public struct MotorJointCreateDesc
    {
        public BodyHandle BodyA;
        public BodyHandle BodyB;
        /// <summary>目标线性偏移 X (BodyA 局部空间)。</summary>
        public FP LinearOffsetX;
        /// <summary>目标线性偏移 Y (BodyA 局部空间)。</summary>
        public FP LinearOffsetY;
        /// <summary>目标角度偏移 (弧度, B 相对 A)。</summary>
        public FP AngularOffset;
        /// <summary>最大线性力 (N)。</summary>
        public FP MaxForce;
        /// <summary>最大扭矩 (N·m)。</summary>
        public FP MaxTorque;
        /// <summary>位置校正系数 (0~1, 推荐 0.3~0.8)。</summary>
        public FP CorrectionFactor;
        public bool CollideConnected;
    }

    /// <summary>
    /// 鼠标关节: 将 BodyB 上局部锚点拉向世界目标; 单 body 关节, 无 BodyA。
    /// <para>功能: <see cref="JointLifecycle.CreateMouseJoint"/>。</para>
    /// <para>设计: Mouse 为单 body 关节, A 端为 world/sentinel, 不参与 island 合并和 NoCollide。</para>
    /// </summary>
    public struct MouseJointCreateDesc
    {
        /// <summary>被拖拽的刚体 (唯一参与体)。</summary>
        public BodyHandle BodyB;
        /// <summary>BodyB 局部锚点 X。</summary>
        public FP LocalAnchorBx;
        /// <summary>BodyB 局部锚点 Y。</summary>
        public FP LocalAnchorBy;
        /// <summary>世界空间拖拽目标点。</summary>
        public FVector2 TargetWorld;
        /// <summary>弹簧频率 (Hz, 推荐 5~30)。</summary>
        public FP Hertz;
        /// <summary>弹簧阻尼比 (推荐 0.7~1.0)。</summary>
        public FP DampingRatio;
        /// <summary>最大拖拽力 (N); 防止极端加速。</summary>
        public FP MaxForce;
    }

    /// <summary>
    /// 关节生命周期 API (创建/销毁)。主线程调用。
    /// <para>功能: M05 — 七种关节创建 + <see cref="DestroyJoint"/>。</para>
    /// </summary>
    public static unsafe class JointLifecycle
    {
        /// <summary>
        /// 从 ECS Chunk 读取实体 PhysTransform (位置 + 旋转)。
        /// <para>功能: 创建关节时捕获参考姿态 — 与 Gather/Scatter 路径一致。</para>
        /// </summary>
        /// <param name="world">物理世界</param>
        /// <param name="entityIndex">EntityIndex</param>
        /// <param name="pos">输出世界位置 (原点)</param>
        /// <param name="rot">输出旋转</param>
        /// <returns>是否成功读取</returns>
        static bool TryReadPhysTransform(ref PhysicsWorld world, int entityIndex, out FVector2 pos, out Rot rot)
        {
            pos = default;
            rot = default;
            if (entityIndex <= 0) return false;
            EntityStore* es = world.EntityStorePtr;
            Archetype* archs = world.ArchetypesPtr;
            EntityInfo* info = es->GetInfoUnchecked(entityIndex);
            if (info->ArchetypeIndex < 0) return false;
            Archetype* arch = &archs[info->ArchetypeIndex];
            int transformBitIndex = world.GatherLookupCache.TransformBitIndex;
            if (!arch->Signature.Has(transformBitIndex)) return false;
            byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
            int row = info->RowInChunk;
            int xfLocal = arch->GetComponentLocalIndex(transformBitIndex);
            int xfField = arch->FieldStartIndices[xfLocal];
            long* px = (long*)(chunkBuf + arch->FieldOffsets[xfField + 0]);
            long* py = (long*)(chunkBuf + arch->FieldOffsets[xfField + 1]);
            long* rc = (long*)(chunkBuf + arch->FieldOffsets[xfField + 2]);
            long* rs = (long*)(chunkBuf + arch->FieldOffsets[xfField + 3]);
            pos = new FVector2(FP.FromRaw(px[row]), FP.FromRaw(py[row]));
            rot = new Rot(FP.FromRaw(rc[row]), FP.FromRaw(rs[row]));
            return true;
        }

        /// <summary>
        /// 读取 BodyCold 局部质心 (IndexMapped)。
        /// <para>功能: 锚点世界化 — 与 <see cref="JointSolverFunc"/> 约定一致。</para>
        /// </summary>
        static FVector2 ReadLocalCenter(SideStoreBlock* cold, int entityIndex)
        {
            FP lcx = FP.FromRaw(((long*)cold->GetArrayRaw(BodyColdFields.LocalCenterX))[entityIndex]);
            FP lcy = FP.FromRaw(((long*)cold->GetArrayRaw(BodyColdFields.LocalCenterY))[entityIndex]);
            return new FVector2(lcx, lcy);
        }

        /// <summary>
        /// 世界锚点 = position + Rotate(rot, localAnchor - localCenter)。
        /// <para>功能: Create 阶段写入 Weld/Revolute 等参考几何。</para>
        /// </summary>
        static FVector2 WorldAnchorFromLocal(SideStoreBlock* cold, int entity, FVector2 pos, Rot rot, FP lax, FP lay)
        {
            FVector2 lc = ReadLocalCenter(cold, entity);
            FVector2 local = new FVector2(lax - lc.X, lay - lc.Y);
            return pos + FMath.RotateVector(rot, local);
        }

        /// <summary>
        /// 当 CollideConnected=false 时, 在分配 Joint 之前前置检查 NoCollide 容量。
        /// 若容量不足返回 false, 创建失败且无任何副作用 (无分配、无链接)。
        /// <para>功能: 前置守卫 — 确保文档要求 "容量不足时创建失败且无副作用" 语义。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="ea">Body A EntityIndex</param>
        /// <param name="eb">Body B EntityIndex</param>
        /// <param name="collideConnected">用户设置; true 时跳过检查直接返回 true</param>
        /// <returns>true 表示可以继续创建; false 表示 NoCollide 槽满, 创建应拒绝</returns>
        static bool PreCheckNoCollideCapacity(ref PhysicsWorld world, int ea, int eb, bool collideConnected)
        {
            if (collideConnected) return true;
            fixed (SideStoreBlock* bc = &world.BodyCold)
            {
                return JointTopology.CanSuppressCollision(bc, ref world.JointStore, ea, eb);
            }
        }

        /// <summary>
        /// 将关节接入 Island 链表与 Body 边链表, 处理 NoCollide。
        /// 对于 Mouse (单 body) 关节, ea=0 (sentinel): 不读取 A 端 island、不链入 A 端边表、不写 NoCollide。
        /// 调用方保证: 当 CollideConnected=false 时, 已通过 <see cref="PreCheckNoCollideCapacity"/>
        /// 验证容量充足, 此处 ApplyNoCollidePair 必定成功 (不再静默降级)。
        /// <para>功能: 七种 Create 共享 — 避免复制 Union/Link 逻辑。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="gid">Global jointId</param>
        /// <param name="ea">Body A EntityIndex (0 = sentinel / Mouse, 跳过 A 端 island/edge)</param>
        /// <param name="eb">Body B EntityIndex</param>
        /// <param name="collideConnected">用户期望的碰撞连接设置</param>
        /// <param name="pool">关节所在类型池指针</param>
        /// <param name="local">池内行索引</param>
        static void AttachJointToIslandAndBodies(ref PhysicsWorld world, int gid, int ea, int eb,
            bool collideConnected, SideStoreBlock* pool, int local)
        {
            fixed (SideStoreBlock* bc = &world.BodyCold)
            {
                int* islandIdArr = (int*)bc->GetArrayRaw(BodyColdFields.IslandId);
                int ia = (ea > 0) ? islandIdArr[ea] : IslandConstants.NullIndex;
                int ib = islandIdArr[eb];

                JointStore.GetGlobalJointIslandSoA(ref world.JointStore,
                    out int* jPrev, out int* jNext, out int* jIsland);

                if (ia != IslandConstants.NullIndex && ib != IslandConstants.NullIndex)
                {
                    int ra = world.IslandStore.FindRoot(ia);
                    int rb = world.IslandStore.FindRoot(ib);
                    if (ra != rb)
                        world.IslandStore.UnionIslands(ra, rb);
                    world.IslandStore.LinkJoint(ra, gid, jPrev, jNext, jIsland);
                }
                else if (ia != IslandConstants.NullIndex)
                    world.IslandStore.LinkJoint(world.IslandStore.FindRoot(ia), gid, jPrev, jNext, jIsland);
                else if (ib != IslandConstants.NullIndex)
                    world.IslandStore.LinkJoint(world.IslandStore.FindRoot(ib), gid, jPrev, jNext, jIsland);

                JointTopology.LinkJointEdges(bc, ref world.JointStore, gid, ea, eb);
                if (!collideConnected)
                {
                    JointTopology.ApplyNoCollidePair(bc, ref world.JointStore, ea, eb, collideConnected: false);
                }
            }
        }

        /// <summary>
        /// 写入公共池前缀 + Global 路由; 返回 false 时无副作用 (所有分配已回滚或未发生)。
        /// 校验包括: (1) 句柄非 Null; (2) WorldIndex 一致; (3) Entity version 匹配且 body 存活;
        /// (4) 若 CollideConnected=false, NoCollide 容量预检通过。
        /// 陈旧/跨世界句柄在此拒绝, 防止后续 Gather/Solver 索引错误实体或越界。
        /// <para>功能: 各 Create 第一步公共模板。</para>
        /// </summary>
        static bool TryAllocateJointRow(ref PhysicsWorld world, JointType type, int ea, int eb,
            BodyHandle hA, BodyHandle hB, bool collideConnected,
            out int gid, out int local, out SideStoreBlock* pool)
        {
            gid = -1;
            local = -1;
            pool = null;
            if (!hA.IsValid || !hB.IsValid) return false;

            byte worldIdx = world.Settings.WorldIndex;
            if (hA.WorldIndex != worldIdx || hB.WorldIndex != worldIdx) return false;

            if (!world.EntityStorePtr->IsAlive(hA.Entity) ||
                !world.EntityStorePtr->IsAlive(hB.Entity))
                return false;

            if (!PreCheckNoCollideCapacity(ref world, ea, eb, collideConnected))
                return false;

            gid = JointStore.AllocateGlobalJointId(ref world.JointStore);
            if (gid < 0) return false;

            pool = JointStore.GetPoolPointer(ref world.JointStore, type);
            local = pool->AllocateOrGrow();
            if (local < 0)
            {
                JointStore.FreeGlobalJointId(ref world.JointStore, gid);
                gid = -1;
                return false;
            }

            ushort* slotRevs = pool->GetRevisions();
            if (slotRevs[local] == 0)
                slotRevs[local] = 1;

            int* gBodies = (int*)world.JointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeBodies);
            int* gType = (int*)world.JointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolJointType);
            int* gLocal = (int*)world.JointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolLocalIndex);
            gBodies[gid * 2 + 0] = ea;
            gBodies[gid * 2 + 1] = eb;
            gType[gid] = (int)type;
            gLocal[gid] = local;

            ((long*)pool->GetArrayRaw(JointPoolCommonFields.BodyHandleA))[local] = unchecked((long)hA.Value);
            ((long*)pool->GetArrayRaw(JointPoolCommonFields.BodyHandleB))[local] = unchecked((long)hB.Value);
            ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA))[local] = ea;
            ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB))[local] = eb;

            int jf = (int)JointUserFlags.Enabled;
            if (collideConnected) jf |= (int)JointUserFlags.CollideConnected;
            ((int*)pool->GetArrayRaw(JointPoolCommonFields.Flags))[local] = jf;
            ((int*)pool->GetArrayRaw(JointPoolCommonFields.IslandGraphSlot))[local] = gid;
            return true;
        }

        /// <summary>
        /// Mouse 关节专用分配: BodyA 为哨兵 (entityIndex=0 / 无效句柄), 仅 BodyB 参与求解与岛合并。
        /// 校验 BodyB: (1) 句柄非 Null; (2) WorldIndex 一致; (3) Entity version 匹配且 body 存活。
        /// <para>功能: <see cref="CreateMouseJoint"/> — 绕过 <see cref="TryAllocateJointRow"/> 对双有效句柄的要求。</para>
        /// </summary>
        static bool TryAllocateMouseJointRow(ref PhysicsWorld world, int entityB, BodyHandle bodyB,
            out int gid, out int local, out SideStoreBlock* pool)
        {
            gid = -1;
            local = -1;
            pool = null;
            if (!bodyB.IsValid || entityB <= 0) return false;
            if (bodyB.WorldIndex != world.Settings.WorldIndex) return false;
            if (!world.EntityStorePtr->IsAlive(bodyB.Entity)) return false;

            gid = JointStore.AllocateGlobalJointId(ref world.JointStore);
            if (gid < 0) return false;

            pool = JointStore.GetPoolPointer(ref world.JointStore, JointType.Mouse);
            local = pool->AllocateOrGrow();
            if (local < 0)
            {
                JointStore.FreeGlobalJointId(ref world.JointStore, gid);
                gid = -1;
                return false;
            }

            ushort* slotRevs = pool->GetRevisions();
            if (slotRevs[local] == 0)
                slotRevs[local] = 1;

            const int entityA = 0;
            int* gBodies = (int*)world.JointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeBodies);
            int* gType = (int*)world.JointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolJointType);
            int* gLocal = (int*)world.JointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolLocalIndex);
            gBodies[gid * 2 + 0] = entityA;
            gBodies[gid * 2 + 1] = entityB;
            gType[gid] = (int)JointType.Mouse;
            gLocal[gid] = local;

            ((long*)pool->GetArrayRaw(JointPoolCommonFields.BodyHandleA))[local] = 0;
            ((long*)pool->GetArrayRaw(JointPoolCommonFields.BodyHandleB))[local] = unchecked((long)bodyB.Value);
            ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA))[local] = entityA;
            ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB))[local] = entityB;

            int jf = (int)JointUserFlags.Enabled;
            jf |= (int)JointUserFlags.CollideConnected;
            ((int*)pool->GetArrayRaw(JointPoolCommonFields.Flags))[local] = jf;
            ((int*)pool->GetArrayRaw(JointPoolCommonFields.IslandGraphSlot))[local] = gid;
            return true;
        }

        /// <summary>
        /// 创建距离关节并返回句柄。
        /// <para>功能: 分配 Global+DistancePool → 写 SoA → Island/Body/NoCollide。</para>
        /// </summary>
        public static JointHandle CreateDistanceJoint(ref PhysicsWorld world, in DistanceJointCreateDesc desc)
        {
            int ea = desc.BodyA.Entity.Index;
            int eb = desc.BodyB.Entity.Index;
            if (!TryAllocateJointRow(ref world, JointType.Distance, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,
                    out int gid, out int local, out SideStoreBlock* pool))
                return JointHandle.Null;

            ((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorAX))[local] = desc.LocalAnchorAx.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorAY))[local] = desc.LocalAnchorAy.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorBX))[local] = desc.LocalAnchorBx.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorBY))[local] = desc.LocalAnchorBy.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.Length))[local] = desc.Length.RawValue;
            FP minL = desc.MinLength;
            FP maxL = desc.MaxLength;
            if (desc.EnableLimit && minL > maxL)
            {
                FP t = minL;
                minL = maxL;
                maxL = t;
            }
            ((long*)pool->GetArrayRaw(DistanceJointColumns.MinLength))[local] = minL.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.MaxLength))[local] = maxL.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.Hertz))[local] = desc.Hertz.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.DampingRatio))[local] = desc.DampingRatio.RawValue;
            int dcfg = 0;
            if (desc.EnableSpring) dcfg |= (int)DistanceJointConfig.EnableSpring;
            if (desc.EnableLimit) dcfg |= (int)DistanceJointConfig.EnableLimit;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.ConfigFlags))[local] = dcfg;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.Impulse))[local] = 0;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseLower))[local] = 0;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseUpper))[local] = 0;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.SoftBiasRate))[local] = 0;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.SoftMassScale))[local] = 0;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.SoftImpulseScale))[local] = 0;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.Bias))[local] = 0;

            AttachJointToIslandAndBodies(ref world, gid, ea, eb, desc.CollideConnected, pool, local);
            ushort rev = JointStore.GetPoolRevision(ref world.JointStore, JointType.Distance, local);
            return new JointHandle(local, JointType.Distance, (ushort)world.Settings.WorldIndex, rev);
        }

        /// <summary>
        /// 创建铰链关节 (相对角约束)。
        /// <para>功能: 写 Revolute 池 + 拓扑。</para>
        /// </summary>
        public static JointHandle CreateRevoluteJoint(ref PhysicsWorld world, in RevoluteJointCreateDesc desc)
        {
            int ea = desc.BodyA.Entity.Index;
            int eb = desc.BodyB.Entity.Index;
            if (!TryAllocateJointRow(ref world, JointType.Revolute, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,
                    out int gid, out int local, out SideStoreBlock* pool))
                return JointHandle.Null;

            FP refAng = desc.ReferenceAngle;
            if (desc.LockCurrentAngle
                && TryReadPhysTransform(ref world, ea, out _, out Rot ra)
                && TryReadPhysTransform(ref world, eb, out _, out Rot rb))
                refAng = FMath.RelativeAngle(rb, ra);

            ((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorAX))[local] = desc.LocalAnchorAx.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorAY))[local] = desc.LocalAnchorAy.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorBX))[local] = desc.LocalAnchorBx.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorBY))[local] = desc.LocalAnchorBy.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.RefAngle))[local] = refAng.RawValue;

            // 角度限制配置
            FP lo = desc.LowerAngle;
            FP hi = desc.UpperAngle;
            if (lo > hi) { FP t = lo; lo = hi; hi = t; }
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.LowerAngle))[local] = lo.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.UpperAngle))[local] = hi.RawValue;

            // 马达配置
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.MotorSpeed))[local] = desc.MotorSpeed.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.MaxMotorTorque))[local] = desc.MaxMotorTorque.RawValue;

            // 角弹簧配置
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.Hertz))[local] = desc.Hertz.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.DampingRatio))[local] = desc.DampingRatio.RawValue;

            // 开关 flag (long 存储, 非零 = 启用)
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.EnableSpring))[local] = desc.EnableSpring ? FP.One.RawValue : FP.Zero.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.EnableLimit))[local] = desc.EnableLimit ? FP.One.RawValue : FP.Zero.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.EnableMotor))[local] = desc.EnableMotor ? FP.One.RawValue : FP.Zero.RawValue;

            // 冲量列清零 (冷启动)
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseX))[local] = 0;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseY))[local] = 0;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringImpulse))[local] = 0;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.MotorImpulse))[local] = 0;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.LowerImpulse))[local] = 0;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.UpperImpulse))[local] = 0;

            AttachJointToIslandAndBodies(ref world, gid, ea, eb, desc.CollideConnected, pool, local);
            ushort rev = JointStore.GetPoolRevision(ref world.JointStore, JointType.Revolute, local);
            return new JointHandle(local, JointType.Revolute, (ushort)world.Settings.WorldIndex, rev);
        }

        /// <summary>
        /// 创建棱柱关节 (垂直于轴的平移锁定)。
        /// <para>功能: 写 Prismatic 池 + 拓扑。</para>
        /// </summary>
        public static JointHandle CreatePrismaticJoint(ref PhysicsWorld world, in PrismaticJointCreateDesc desc)
        {
            int ea = desc.BodyA.Entity.Index;
            int eb = desc.BodyB.Entity.Index;
            if (!TryAllocateJointRow(ref world, JointType.Prismatic, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,
                    out int gid, out int local, out SideStoreBlock* pool))
                return JointHandle.Null;

            FVector2 ax = new FVector2(desc.LocalAxisX, desc.LocalAxisY);
            ax = FVector2.Normalize(ax);
            if (ax.LengthSquared() < FP.FromFloat(1e-16f))
                ax = new FVector2(FP.One, FP.Zero);

            FP refAng = desc.ReferenceAngle;
            if (desc.LockCurrentAngle
                && TryReadPhysTransform(ref world, ea, out _, out Rot ra)
                && TryReadPhysTransform(ref world, eb, out _, out Rot rb))
                refAng = FMath.RelativeAngle(rb, ra);

            ((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAxisX))[local] = ax.X.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAxisY))[local] = ax.Y.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorAX))[local] = desc.LocalAnchorAx.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorAY))[local] = desc.LocalAnchorAy.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorBX))[local] = desc.LocalAnchorBx.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorBY))[local] = desc.LocalAnchorBy.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.ReferenceAngle))[local] = refAng.RawValue;
            FP lo = desc.LowerTranslation;
            FP hi = desc.UpperTranslation;
            if (lo > hi)
            {
                FP t = lo;
                lo = hi;
                hi = t;
            }
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.LowerTranslation))[local] = lo.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.UpperTranslation))[local] = hi.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.MotorSpeed))[local] = desc.MotorSpeed.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.MaxMotorForce))[local] = desc.MaxMotorForce.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.Hertz))[local] = desc.Hertz.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.DampingRatio))[local] = desc.DampingRatio.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.EnableSpring))[local] = desc.EnableSpring ? FP.One.RawValue : FP.Zero.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.EnableLimit))[local] = desc.EnableLimit ? FP.One.RawValue : FP.Zero.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.EnableMotor))[local] = desc.EnableMotor ? FP.One.RawValue : FP.Zero.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseX))[local] = 0;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseY))[local] = 0;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.SpringImpulse))[local] = 0;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.MotorImpulse))[local] = 0;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.LowerImpulse))[local] = 0;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.UpperImpulse))[local] = 0;

            AttachJointToIslandAndBodies(ref world, gid, ea, eb, desc.CollideConnected, pool, local);
            ushort rev = JointStore.GetPoolRevision(ref world.JointStore, JointType.Prismatic, local);
            return new JointHandle(local, JointType.Prismatic, (ushort)world.Settings.WorldIndex, rev);
        }

        /// <summary>
        /// 创建焊接关节 (位置双轴 + 相对角锁定参考为创建瞬间)。
        /// <para>功能: 写 Weld 池 + 拓扑。</para>
        /// </summary>
        public static JointHandle CreateWeldJoint(ref PhysicsWorld world, in WeldJointCreateDesc desc)
        {
            int ea = desc.BodyA.Entity.Index;
            int eb = desc.BodyB.Entity.Index;
            if (!TryAllocateJointRow(ref world, JointType.Weld, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,
                    out int gid, out int local, out SideStoreBlock* pool))
                return JointHandle.Null;

            fixed (SideStoreBlock* cold = &world.BodyCold)
            {
                if (!TryReadPhysTransform(ref world, ea, out FVector2 pa, out Rot ra)
                    || !TryReadPhysTransform(ref world, eb, out FVector2 pb, out Rot rb))
                {
                    pool->Free(local);
                    JointStore.FreeGlobalJointId(ref world.JointStore, gid);
                    return JointHandle.Null;
                }

                FP refAngle = FMath.RelativeAngle(rb, ra);

                ((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorAX))[local] = desc.LocalAnchorAx.RawValue;
                ((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorAY))[local] = desc.LocalAnchorAy.RawValue;
                ((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorBX))[local] = desc.LocalAnchorBx.RawValue;
                ((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorBY))[local] = desc.LocalAnchorBy.RawValue;
                ((long*)pool->GetArrayRaw(WeldJointColumns.RefAngle))[local] = refAngle.RawValue;
                ((long*)pool->GetArrayRaw(WeldJointColumns.LinearHertz))[local] = desc.LinearHertz.RawValue;
                ((long*)pool->GetArrayRaw(WeldJointColumns.LinearDampingRatio))[local] = desc.LinearDampingRatio.RawValue;
                ((long*)pool->GetArrayRaw(WeldJointColumns.AngularHertz))[local] = desc.AngularHertz.RawValue;
                ((long*)pool->GetArrayRaw(WeldJointColumns.AngularDampingRatio))[local] = desc.AngularDampingRatio.RawValue;
                ((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseX))[local] = 0;
                ((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseY))[local] = 0;
                ((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseA))[local] = 0;
            }

            AttachJointToIslandAndBodies(ref world, gid, ea, eb, desc.CollideConnected, pool, local);
            ushort rev = JointStore.GetPoolRevision(ref world.JointStore, JointType.Weld, local);
            return new JointHandle(local, JointType.Weld, (ushort)world.Settings.WorldIndex, rev);
        }

        /// <summary>
        /// 创建车轮关节：悬架轴上平移 (弹簧/极限) + 垂直滑动约束 + 可选相对角速度马达；<b>不锁定相对转角</b>。
        /// <para>功能: 写 Wheel 池 + 拓扑。</para>
        /// </summary>
        public static JointHandle CreateWheelJoint(ref PhysicsWorld world, in WheelJointCreateDesc desc)
        {
            int ea = desc.BodyA.Entity.Index;
            int eb = desc.BodyB.Entity.Index;
            if (!TryAllocateJointRow(ref world, JointType.Wheel, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,
                    out int gid, out int local, out SideStoreBlock* pool))
                return JointHandle.Null;

            FVector2 sax = new FVector2(desc.LocalSuspensionAxisX, desc.LocalSuspensionAxisY);
            sax = FVector2.Normalize(sax);
            if (sax.LengthSquared() < FP.FromFloat(1e-16f))
                sax = new FVector2(FP.Zero, FP.One);

            ((long*)pool->GetArrayRaw(WheelJointColumns.LocalSuspensionAxisX))[local] = sax.X.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.LocalSuspensionAxisY))[local] = sax.Y.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.LocalAnchorAX))[local] = desc.LocalAnchorAx.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.LocalAnchorAY))[local] = desc.LocalAnchorAy.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.LocalAnchorBX))[local] = desc.LocalAnchorBx.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.LocalAnchorBY))[local] = desc.LocalAnchorBy.RawValue;

            FP lo = desc.LowerTranslation;
            FP hi = desc.UpperTranslation;
            if (lo > hi)
            {
                FP t = lo;
                lo = hi;
                hi = t;
            }
            ((long*)pool->GetArrayRaw(WheelJointColumns.LowerTranslation))[local] = lo.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.UpperTranslation))[local] = hi.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.Hertz))[local] = desc.Hertz.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.DampingRatio))[local] = desc.DampingRatio.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.MotorSpeed))[local] = desc.MotorSpeed.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.MaxMotorTorque))[local] = desc.MaxMotorTorque.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.EnableSpring))[local] = desc.EnableSpring ? FP.One.RawValue : FP.Zero.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.EnableLimit))[local] = desc.EnableLimit ? FP.One.RawValue : FP.Zero.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.EnableMotor))[local] = desc.EnableMotor ? FP.One.RawValue : FP.Zero.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.PerpImpulse))[local] = 0;
            ((long*)pool->GetArrayRaw(WheelJointColumns.SpringImpulse))[local] = 0;
            ((long*)pool->GetArrayRaw(WheelJointColumns.MotorImpulse))[local] = 0;
            ((long*)pool->GetArrayRaw(WheelJointColumns.LowerImpulse))[local] = 0;
            ((long*)pool->GetArrayRaw(WheelJointColumns.UpperImpulse))[local] = 0;

            AttachJointToIslandAndBodies(ref world, gid, ea, eb, desc.CollideConnected, pool, local);
            ushort rev = JointStore.GetPoolRevision(ref world.JointStore, JointType.Wheel, local);
            return new JointHandle(local, JointType.Wheel, (ushort)world.Settings.WorldIndex, rev);
        }

        /// <summary>
        /// 创建马达关节 (相对线/角位置驱动 + 力矩限制)。
        /// <para>功能: 写 Motor 池 + 拓扑。</para>
        /// </summary>
        public static JointHandle CreateMotorJoint(ref PhysicsWorld world, in MotorJointCreateDesc desc)
        {
            int ea = desc.BodyA.Entity.Index;
            int eb = desc.BodyB.Entity.Index;
            if (!TryAllocateJointRow(ref world, JointType.Motor, ea, eb, desc.BodyA, desc.BodyB, desc.CollideConnected,
                    out int gid, out int local, out SideStoreBlock* pool))
                return JointHandle.Null;

            ((long*)pool->GetArrayRaw(MotorJointColumns.LinearOffsetX))[local] = desc.LinearOffsetX.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.LinearOffsetY))[local] = desc.LinearOffsetY.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.AngularOffset))[local] = desc.AngularOffset.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.MaxForce))[local] = desc.MaxForce.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.MaxTorque))[local] = desc.MaxTorque.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.CorrectionFactor))[local] = desc.CorrectionFactor.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseX))[local] = 0;
            ((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseY))[local] = 0;
            ((long*)pool->GetArrayRaw(MotorJointColumns.AngularImpulse))[local] = 0;

            AttachJointToIslandAndBodies(ref world, gid, ea, eb, desc.CollideConnected, pool, local);
            ushort rev = JointStore.GetPoolRevision(ref world.JointStore, JointType.Motor, local);
            return new JointHandle(local, JointType.Motor, (ushort)world.Settings.WorldIndex, rev);
        }

        /// <summary>
        /// 创建鼠标关节 (2 轴位置软约束到世界点)。
        /// <para>功能: 写 Mouse 池 + 拓扑。</para>
        /// </summary>
        public static JointHandle CreateMouseJoint(ref PhysicsWorld world, in MouseJointCreateDesc desc)
        {
            int eb = desc.BodyB.Entity.Index;
            if (!TryAllocateMouseJointRow(ref world, eb, desc.BodyB, out int gid, out int local, out SideStoreBlock* pool))
                return JointHandle.Null;

            ((long*)pool->GetArrayRaw(MouseJointColumns.TargetWorldX))[local] = desc.TargetWorld.X.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.TargetWorldY))[local] = desc.TargetWorld.Y.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.LocalAnchorBX))[local] = desc.LocalAnchorBx.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.LocalAnchorBY))[local] = desc.LocalAnchorBy.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.Hertz))[local] = desc.Hertz.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.DampingRatio))[local] = desc.DampingRatio.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.MaxForce))[local] = desc.MaxForce.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseX))[local] = 0;
            ((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseY))[local] = 0;
            ((long*)pool->GetArrayRaw(MouseJointColumns.AngularImpulse))[local] = 0;

            AttachJointToIslandAndBodies(ref world, gid, 0, eb, collideConnected: true, pool, local);
            ushort rev = JointStore.GetPoolRevision(ref world.JointStore, JointType.Mouse, local);
            return new JointHandle(local, JointType.Mouse, (ushort)world.Settings.WorldIndex, rev);
        }

        /// <summary>
        /// 销毁关节 (任意类型), 解除拓扑与释放槽位。
        /// <para>功能: Unlink Island → 摘除边表 → 清 NoCollide → Free Pool+Global。</para>
        /// </summary>
        public static bool DestroyJoint(ref PhysicsWorld world, JointHandle handle)
        {
            if (!JointStore.TryResolveJoint(ref world.JointStore, handle, out JointType type, out int local))
                return false;

            SideStoreBlock* pool = JointStore.GetPoolPointer(ref world.JointStore, type);
            int gid = ((int*)pool->GetArrayRaw(JointPoolCommonFields.IslandGraphSlot))[local];
            int ea = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA))[local];
            int eb = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB))[local];

            JointStore.RemoveJointFromAwakeDenseList(ref world.JointStore, gid);

            JointStore.GetGlobalJointIslandSoA(ref world.JointStore,
                out int* jPrev, out int* jNext, out int* jIsland);
            int isl = jIsland[gid];
            if (isl != IslandConstants.NullIndex)
            {
                world.IslandStore.UnlinkJoint(isl, gid, jPrev, jNext, jIsland);
                world.IslandStore.MarkDirty(isl);
            }

            fixed (SideStoreBlock* bc = &world.BodyCold)
            {
                JointTopology.UnlinkJointEdges(bc, ref world.JointStore, gid, ea, eb);
                int fl = ((int*)pool->GetArrayRaw(JointPoolCommonFields.Flags))[local];
                if ((fl & (int)JointUserFlags.CollideConnected) == 0)
                    JointTopology.ClearNoCollidePair(bc, ref world.JointStore, ea, eb);
            }

            pool->Free(local);
            JointStore.FreeGlobalJointId(ref world.JointStore, gid);
            return true;
        }
    }
}
