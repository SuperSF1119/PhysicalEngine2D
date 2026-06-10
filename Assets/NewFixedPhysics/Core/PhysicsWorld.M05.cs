// ═══════════════════════════════════════════════════════════════════════════════
// PhysicsWorld.M05.cs
// 计划归属: impl-m05 — M05 关节约束 (partial PhysicsWorld 扩展)
// 计划文件: c:\Users\Administrator\.cursor\plans\ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/PhysicsWorld.md
// 功能概述: 将 JointLifecycle 创建/销毁 API 暴露为 PhysicsWorld 成员, 并提供运行时参数 setter/getter。
// ═══════════════════════════════════════════════════════════════════════════════

using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    /// <summary>
    /// PhysicsWorld 的 M05 关节扩展方法 (创建/销毁 + 运行时参数配置)。
    /// <para>setter 修改配置列后清零对应暖冲量并 Wake 关联 island。</para>
    /// </summary>
    public  unsafe partial struct PhysicsWorld
    {
        // ═══════════════════════════════════════════════════════════════════════
        // 创建 API
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建距离关节。
        /// <para>功能: 转发 <see cref="JointLifecycle.CreateDistanceJoint"/>。</para>
        /// </summary>
        /// <param name="desc">创建参数</param>
        /// <returns>关节句柄; 分配或拓扑失败时为 <see cref="JointHandle.Null"/></returns>
        public JointHandle CreateDistanceJoint(in DistanceJointCreateDesc desc)
        {
            return JointLifecycle.CreateDistanceJoint(ref this, in desc);
        }

        /// <summary>
        /// 创建铰链关节 (相对角约束 + 可选 limit/motor/spring)。
        /// <para>功能: 转发 <see cref="JointLifecycle.CreateRevoluteJoint"/>。</para>
        /// </summary>
        public JointHandle CreateRevoluteJoint(in RevoluteJointCreateDesc desc)
        {
            return JointLifecycle.CreateRevoluteJoint(ref this, in desc);
        }

        /// <summary>
        /// 创建棱柱关节 (沿 BodyA 局部轴滑动 + 可选 limit/motor/spring)。
        /// <para>功能: 转发 <see cref="JointLifecycle.CreatePrismaticJoint"/>。</para>
        /// </summary>
        public JointHandle CreatePrismaticJoint(in PrismaticJointCreateDesc desc)
        {
            return JointLifecycle.CreatePrismaticJoint(ref this, in desc);
        }

        /// <summary>
        /// 创建焊接关节 (锁定相对位姿, 可配置线性/角度柔性)。
        /// <para>功能: 转发 <see cref="JointLifecycle.CreateWeldJoint"/>。</para>
        /// </summary>
        public JointHandle CreateWeldJoint(in WeldJointCreateDesc desc)
        {
            return JointLifecycle.CreateWeldJoint(ref this, in desc);
        }

        /// <summary>
        /// 创建车轮关节 (悬架弹簧 + 横向约束 + 可选 motor/limit)。
        /// <para>功能: 转发 <see cref="JointLifecycle.CreateWheelJoint"/>。</para>
        /// </summary>
        public JointHandle CreateWheelJoint(in WheelJointCreateDesc desc)
        {
            return JointLifecycle.CreateWheelJoint(ref this, in desc);
        }

        /// <summary>
        /// 创建马达关节 (线性+角度偏移驱动, 带力/扭矩限制)。
        /// <para>功能: 转发 <see cref="JointLifecycle.CreateMotorJoint"/>。</para>
        /// </summary>
        public JointHandle CreateMotorJoint(in MotorJointCreateDesc desc)
        {
            return JointLifecycle.CreateMotorJoint(ref this, in desc);
        }

        /// <summary>
        /// 创建鼠标关节 (单 body, 将 BodyB 锚点拉向世界目标)。
        /// <para>功能: 转发 <see cref="JointLifecycle.CreateMouseJoint"/>。</para>
        /// </summary>
        public JointHandle CreateMouseJoint(in MouseJointCreateDesc desc)
        {
            return JointLifecycle.CreateMouseJoint(ref this, in desc);
        }

        /// <summary>
        /// 销毁任意类型关节。
        /// <para>功能: 转发 <see cref="JointLifecycle.DestroyJoint"/>。</para>
        /// </summary>
        /// <param name="handle">句柄</param>
        /// <returns>是否成功</returns>
        public bool DestroyJoint(JointHandle handle)
        {
            return JointLifecycle.DestroyJoint(ref this, handle);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 运行时 setter/getter — 通用解析辅助
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 解析关节句柄并验证类型匹配, 输出 pool 指针和 pool 内行索引。
        /// <para>功能: 所有类型专用 setter/getter 前置解析; 类型不匹配时返回 false, 防止跨类型列号写入错误池。</para>
        /// </summary>
        /// <param name="handle">用户句柄</param>
        /// <param name="expectedType">调用方期望的关节类型</param>
        /// <param name="pool">输出池指针</param>
        /// <param name="pl">输出池内行索引</param>
        /// <returns>句柄有效且类型匹配则 true</returns>
        private bool TryResolvePool(JointHandle handle, JointType expectedType, out SideStoreBlock* pool, out int pl)
        {
            pool = null;
            pl = 0;
            if (!JointStore.TryResolveJoint(ref JointStore, handle, out JointType type, out int poolLocal))
                return false;
            if (type != expectedType)
                return false;
            pool = JointStore.GetPoolPointer(ref JointStore, type);
            pl = poolLocal;
            return true;
        }

        /// <summary>
        /// 写入单个 long 列的值 (Q31.32)。
        /// <para>功能: setter 辅助 — 写入后清零冲量列可选。</para>
        /// </summary>
        private static void WriteColumn(SideStoreBlock* pool, int pl, int column, FP value)
        {
            ((long*)pool->GetArrayRaw(column))[pl] = value.RawValue;
        }

        /// <summary>
        /// 唤醒关节关联的 island: 读取双端 body 的 IslandId, 若任一端 island 处于 Sleeping 状态
        /// 则将其移入 AwakeIslands 列表。确保参数修改后下一帧立即参与求解。
        /// <para>功能: 所有运行时 setter 修改关节配置后调用 — M06 休眠语义要求。</para>
        /// </summary>
        /// <param name="pool">关节类型池指针</param>
        /// <param name="pl">池内行索引</param>
        private void WakeJointBodies(SideStoreBlock* pool, int pl)
        {
            int ea = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA))[pl];
            int eb = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB))[pl];
            fixed (SideStoreBlock* bc = &BodyCold)
            {
                int* islandIds = (int*)bc->GetArrayRaw(BodyColdFields.IslandId);
                TryWakeIslandIfSleeping(ea > 0 ? islandIds[ea] : IslandConstants.NullIndex);
                TryWakeIslandIfSleeping(islandIds[eb]);
            }
        }

        /// <summary>
        /// 若 island 处于 Sleeping 状态, 执行完整唤醒 (清 SleepMask + 恢复 Contact/Joint SetIndex)。
        /// <para>功能: WakeJointBodies 内部辅助 — 路由到 SleepWake.WakeIsland 确保全面副作用。</para>
        /// <para>M06 审阅修复: 原实现仅翻 island.SetIndex + AddToAwakeList, 缺少 SleepMask 清除
        /// 和 Contact/Joint SetIndex 恢复。路由到 SleepWake.WakeIsland 保证一致性。</para>
        /// </summary>
        /// <param name="islandId">island ID (NullIndex 时跳过)</param>
        private void TryWakeIslandIfSleeping(int islandId)
        {
            if (islandId == IslandConstants.NullIndex) return;
            ref Island island = ref IslandStore.GetIslandRef(islandId);
            if (island.SetIndex != IslandConstants.SleepingSetIndex) return;

            fixed (SideStoreBlock* bc = &BodyCold)
            fixed (ContactStore* cs = &ContactStore)
            fixed (SideStoreBlock* jg = &JointStore.GlobalJointBlock)
            {
                SleepWake.WakeIsland(
                    ref IslandStore, islandId, bc, ref *cs,
                    jg, EntityStorePtr, ArchetypesPtr);
            }
        }

        /// <summary>
        /// 读取单个 long 列的值 (Q31.32)。
        /// <para>功能: getter 辅助。</para>
        /// </summary>
        private static FP ReadColumn(SideStoreBlock* pool, int pl, int column)
        {
            return FP.FromRaw(((long*)pool->GetArrayRaw(column))[pl]);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Distance Joint setter/getter
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置距离关节目标长度。修改后清零主冲量并唤醒关联 island。
        /// </summary>
        public void SetDistanceJointLength(JointHandle handle, FP length)
        {
            if (!TryResolvePool(handle, JointType.Distance, out var pool, out int pl)) return;
            WriteColumn(pool, pl, DistanceJointColumns.Length, length);
            WriteColumn(pool, pl, DistanceJointColumns.Impulse, FP.Zero);
            WriteColumn(pool, pl, DistanceJointColumns.SoftBiasRate, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置距离关节弹簧启用及参数 (Hertz/DampingRatio)。修改后清零弹簧冲量并唤醒关联 island。
        /// </summary>
        public void SetDistanceJointSpring(JointHandle handle, bool enable, FP hertz, FP dampingRatio)
        {
            if (!TryResolvePool(handle, JointType.Distance, out var pool, out int pl)) return;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.ConfigFlags))[pl] =
                SetFlag(((long*)pool->GetArrayRaw(DistanceJointColumns.ConfigFlags))[pl],
                    (long)DistanceJointConfig.EnableSpring, enable);
            WriteColumn(pool, pl, DistanceJointColumns.Hertz, hertz);
            WriteColumn(pool, pl, DistanceJointColumns.DampingRatio, dampingRatio);
            WriteColumn(pool, pl, DistanceJointColumns.Impulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置距离关节限制范围。修改后清零限制冲量并唤醒关联 island。
        /// </summary>
        public void SetDistanceJointLimits(JointHandle handle, bool enable, FP minLength, FP maxLength)
        {
            if (!TryResolvePool(handle, JointType.Distance, out var pool, out int pl)) return;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.ConfigFlags))[pl] =
                SetFlag(((long*)pool->GetArrayRaw(DistanceJointColumns.ConfigFlags))[pl],
                    (long)DistanceJointConfig.EnableLimit, enable);
            WriteColumn(pool, pl, DistanceJointColumns.MinLength, minLength);
            WriteColumn(pool, pl, DistanceJointColumns.MaxLength, maxLength);
            WriteColumn(pool, pl, DistanceJointColumns.ImpulseLower, FP.Zero);
            WriteColumn(pool, pl, DistanceJointColumns.ImpulseUpper, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Revolute Joint setter/getter
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置铰链关节角度限制。修改后清零限制冲量并唤醒关联 island。
        /// </summary>
        public void SetRevoluteJointLimits(JointHandle handle, bool enable, FP lowerAngle, FP upperAngle)
        {
            if (!TryResolvePool(handle, JointType.Revolute, out var pool, out int pl)) return;
            WriteColumn(pool, pl, RevoluteJointColumns.EnableLimit, enable ? FP.One : FP.Zero);
            WriteColumn(pool, pl, RevoluteJointColumns.LowerAngle, lowerAngle);
            WriteColumn(pool, pl, RevoluteJointColumns.UpperAngle, upperAngle);
            WriteColumn(pool, pl, RevoluteJointColumns.LowerImpulse, FP.Zero);
            WriteColumn(pool, pl, RevoluteJointColumns.UpperImpulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置铰链关节马达参数。修改后清零马达冲量并唤醒关联 island。
        /// </summary>
        public void SetRevoluteJointMotor(JointHandle handle, bool enable, FP motorSpeed, FP maxMotorTorque)
        {
            if (!TryResolvePool(handle, JointType.Revolute, out var pool, out int pl)) return;
            WriteColumn(pool, pl, RevoluteJointColumns.EnableMotor, enable ? FP.One : FP.Zero);
            WriteColumn(pool, pl, RevoluteJointColumns.MotorSpeed, motorSpeed);
            WriteColumn(pool, pl, RevoluteJointColumns.MaxMotorTorque, maxMotorTorque);
            WriteColumn(pool, pl, RevoluteJointColumns.MotorImpulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置铰链关节角弹簧参数。修改后清零弹簧冲量并唤醒关联 island。
        /// </summary>
        public void SetRevoluteJointSpring(JointHandle handle, bool enable, FP hertz, FP dampingRatio)
        {
            if (!TryResolvePool(handle, JointType.Revolute, out var pool, out int pl)) return;
            WriteColumn(pool, pl, RevoluteJointColumns.EnableSpring, enable ? FP.One : FP.Zero);
            WriteColumn(pool, pl, RevoluteJointColumns.Hertz, hertz);
            WriteColumn(pool, pl, RevoluteJointColumns.DampingRatio, dampingRatio);
            WriteColumn(pool, pl, RevoluteJointColumns.SpringImpulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Prismatic Joint setter/getter
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置棱柱关节平移限制。修改后清零限制冲量并唤醒关联 island。
        /// </summary>
        public void SetPrismaticJointLimits(JointHandle handle, bool enable, FP lower, FP upper)
        {
            if (!TryResolvePool(handle, JointType.Prismatic, out var pool, out int pl)) return;
            WriteColumn(pool, pl, PrismaticJointColumns.EnableLimit, enable ? FP.One : FP.Zero);
            WriteColumn(pool, pl, PrismaticJointColumns.LowerTranslation, lower);
            WriteColumn(pool, pl, PrismaticJointColumns.UpperTranslation, upper);
            WriteColumn(pool, pl, PrismaticJointColumns.LowerImpulse, FP.Zero);
            WriteColumn(pool, pl, PrismaticJointColumns.UpperImpulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置棱柱关节马达参数。修改后清零马达冲量并唤醒关联 island。
        /// </summary>
        public void SetPrismaticJointMotor(JointHandle handle, bool enable, FP motorSpeed, FP maxMotorForce)
        {
            if (!TryResolvePool(handle, JointType.Prismatic, out var pool, out int pl)) return;
            WriteColumn(pool, pl, PrismaticJointColumns.EnableMotor, enable ? FP.One : FP.Zero);
            WriteColumn(pool, pl, PrismaticJointColumns.MotorSpeed, motorSpeed);
            WriteColumn(pool, pl, PrismaticJointColumns.MaxMotorForce, maxMotorForce);
            WriteColumn(pool, pl, PrismaticJointColumns.MotorImpulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置棱柱关节弹簧参数。修改后清零弹簧冲量并唤醒关联 island。
        /// </summary>
        public void SetPrismaticJointSpring(JointHandle handle, bool enable, FP hertz, FP dampingRatio)
        {
            if (!TryResolvePool(handle, JointType.Prismatic, out var pool, out int pl)) return;
            WriteColumn(pool, pl, PrismaticJointColumns.EnableSpring, enable ? FP.One : FP.Zero);
            WriteColumn(pool, pl, PrismaticJointColumns.Hertz, hertz);
            WriteColumn(pool, pl, PrismaticJointColumns.DampingRatio, dampingRatio);
            WriteColumn(pool, pl, PrismaticJointColumns.SpringImpulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Weld Joint setter/getter
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置焊接关节线性柔性参数。修改后清零线性冲量并唤醒关联 island。
        /// </summary>
        public void SetWeldJointLinearSoftness(JointHandle handle, FP hertz, FP dampingRatio)
        {
            if (!TryResolvePool(handle, JointType.Weld, out var pool, out int pl)) return;
            WriteColumn(pool, pl, WeldJointColumns.LinearHertz, hertz);
            WriteColumn(pool, pl, WeldJointColumns.LinearDampingRatio, dampingRatio);
            WriteColumn(pool, pl, WeldJointColumns.ImpulseX, FP.Zero);
            WriteColumn(pool, pl, WeldJointColumns.ImpulseY, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置焊接关节角度柔性参数。修改后清零角度冲量并唤醒关联 island。
        /// </summary>
        public void SetWeldJointAngularSoftness(JointHandle handle, FP hertz, FP dampingRatio)
        {
            if (!TryResolvePool(handle, JointType.Weld, out var pool, out int pl)) return;
            WriteColumn(pool, pl, WeldJointColumns.AngularHertz, hertz);
            WriteColumn(pool, pl, WeldJointColumns.AngularDampingRatio, dampingRatio);
            WriteColumn(pool, pl, WeldJointColumns.ImpulseA, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Wheel Joint setter/getter
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置车轮关节悬架弹簧参数。修改后清零弹簧冲量并唤醒关联 island。
        /// </summary>
        public void SetWheelJointSpring(JointHandle handle, bool enable, FP hertz, FP dampingRatio)
        {
            if (!TryResolvePool(handle, JointType.Wheel, out var pool, out int pl)) return;
            WriteColumn(pool, pl, WheelJointColumns.EnableSpring, enable ? FP.One : FP.Zero);
            WriteColumn(pool, pl, WheelJointColumns.Hertz, hertz);
            WriteColumn(pool, pl, WheelJointColumns.DampingRatio, dampingRatio);
            WriteColumn(pool, pl, WheelJointColumns.SpringImpulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置车轮关节轴向限制。修改后清零限制冲量并唤醒关联 island。
        /// </summary>
        public void SetWheelJointLimits(JointHandle handle, bool enable, FP lower, FP upper)
        {
            if (!TryResolvePool(handle, JointType.Wheel, out var pool, out int pl)) return;
            WriteColumn(pool, pl, WheelJointColumns.EnableLimit, enable ? FP.One : FP.Zero);
            WriteColumn(pool, pl, WheelJointColumns.LowerTranslation, lower);
            WriteColumn(pool, pl, WheelJointColumns.UpperTranslation, upper);
            WriteColumn(pool, pl, WheelJointColumns.LowerImpulse, FP.Zero);
            WriteColumn(pool, pl, WheelJointColumns.UpperImpulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置车轮关节旋转马达参数。修改后清零马达冲量并唤醒关联 island。
        /// </summary>
        public void SetWheelJointMotor(JointHandle handle, bool enable, FP motorSpeed, FP maxMotorTorque)
        {
            if (!TryResolvePool(handle, JointType.Wheel, out var pool, out int pl)) return;
            WriteColumn(pool, pl, WheelJointColumns.EnableMotor, enable ? FP.One : FP.Zero);
            WriteColumn(pool, pl, WheelJointColumns.MotorSpeed, motorSpeed);
            WriteColumn(pool, pl, WheelJointColumns.MaxMotorTorque, maxMotorTorque);
            WriteColumn(pool, pl, WheelJointColumns.MotorImpulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Motor Joint setter/getter
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置马达关节线性偏移。修改后清零线性冲量并唤醒关联 island。
        /// </summary>
        public void SetMotorJointLinearOffset(JointHandle handle, FP offsetX, FP offsetY)
        {
            if (!TryResolvePool(handle, JointType.Motor, out var pool, out int pl)) return;
            WriteColumn(pool, pl, MotorJointColumns.LinearOffsetX, offsetX);
            WriteColumn(pool, pl, MotorJointColumns.LinearOffsetY, offsetY);
            WriteColumn(pool, pl, MotorJointColumns.LinearImpulseX, FP.Zero);
            WriteColumn(pool, pl, MotorJointColumns.LinearImpulseY, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置马达关节角度偏移。修改后清零角度冲量并唤醒关联 island。
        /// </summary>
        public void SetMotorJointAngularOffset(JointHandle handle, FP angularOffset)
        {
            if (!TryResolvePool(handle, JointType.Motor, out var pool, out int pl)) return;
            WriteColumn(pool, pl, MotorJointColumns.AngularOffset, angularOffset);
            WriteColumn(pool, pl, MotorJointColumns.AngularImpulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置马达关节力/扭矩限制和校正系数。修改后唤醒关联 island。
        /// </summary>
        public void SetMotorJointForceParams(JointHandle handle, FP maxForce, FP maxTorque, FP correctionFactor)
        {
            if (!TryResolvePool(handle, JointType.Motor, out var pool, out int pl)) return;
            WriteColumn(pool, pl, MotorJointColumns.MaxForce, maxForce);
            WriteColumn(pool, pl, MotorJointColumns.MaxTorque, maxTorque);
            WriteColumn(pool, pl, MotorJointColumns.CorrectionFactor, correctionFactor);
            WakeJointBodies(pool, pl);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Mouse Joint setter/getter
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置鼠标关节世界目标点。不清零冲量 (连续拖拽时保持暖启动)。唤醒关联 island。
        /// </summary>
        public void SetMouseJointTarget(JointHandle handle, FVector2 target)
        {
            if (!TryResolvePool(handle, JointType.Mouse, out var pool, out int pl)) return;
            WriteColumn(pool, pl, MouseJointColumns.TargetWorldX, target.X);
            WriteColumn(pool, pl, MouseJointColumns.TargetWorldY, target.Y);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置鼠标关节弹簧参数。修改后清零线性冲量并唤醒关联 island。
        /// </summary>
        public void SetMouseJointSpring(JointHandle handle, FP hertz, FP dampingRatio)
        {
            if (!TryResolvePool(handle, JointType.Mouse, out var pool, out int pl)) return;
            WriteColumn(pool, pl, MouseJointColumns.Hertz, hertz);
            WriteColumn(pool, pl, MouseJointColumns.DampingRatio, dampingRatio);
            WriteColumn(pool, pl, MouseJointColumns.ImpulseX, FP.Zero);
            WriteColumn(pool, pl, MouseJointColumns.ImpulseY, FP.Zero);
            WriteColumn(pool, pl, MouseJointColumns.AngularImpulse, FP.Zero);
            WakeJointBodies(pool, pl);
        }

        /// <summary>
        /// 设置鼠标关节最大力。修改后唤醒关联 island。
        /// </summary>
        public void SetMouseJointMaxForce(JointHandle handle, FP maxForce)
        {
            if (!TryResolvePool(handle, JointType.Mouse, out var pool, out int pl)) return;
            WriteColumn(pool, pl, MouseJointColumns.MaxForce, maxForce);
            WakeJointBodies(pool, pl);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 辅助: 位域 flag 操作
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置或清除 long flag 位。
        /// </summary>
        private static long SetFlag(long current, long bit, bool value)
        {
            return value ? (current | bit) : (current & ~bit);
        }
    }
}
