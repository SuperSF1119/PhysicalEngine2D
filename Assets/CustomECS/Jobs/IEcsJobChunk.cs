using System.Runtime.CompilerServices;

namespace CustomECS
{
    /// <summary>
    /// Chunk 级并行 Job 接口。
    /// 用户实现 <see cref="Execute(in GatheredChunkInfo, int)"/> 在每个 Chunk 上进行 SIMD 全槽计算或掩码规约。
    /// </summary>
    public interface IEcsJobChunk
    {
        /// <summary>
        /// 执行单个 Chunk 的逻辑。
        /// </summary>
        /// <param name="chunkInfo">Query 收集到的 Chunk 信息。</param>
        /// <param name="chunkIndex">该 Chunk 在收集列表中的索引。</param>
        void Execute(in GatheredChunkInfo chunkInfo, int chunkIndex);
    }

    /// <summary>
    /// AliveMask 辅助工具集合（Burst 友好的内联方法）。
    /// 提供 long / int / float 三种返回类型，方便不同运算场景直接参与计算而无需额外类型转换。
    /// 所有方法均标记 AggressiveInlining，Burst 编译后为极少量机器指令。
    /// </summary>
    public static unsafe class AliveMaskUtil
    {
        /// <summary>
        /// 提取第 i 位的 alive 值：alive 返回 1L，dead 返回 0L。
        /// 适用于与 long 类型数据（如指针偏移、大范围索引）直接相乘的无分支计算。
        /// Burst 内联为 2 条指令：shr + and。
        /// </summary>
        /// <param name="mask">AliveMask 位图起始指针。</param>
        /// <param name="i">实体在 Chunk 内的槽位索引。</param>
        /// <returns>1L（存活）或 0L（已销毁）。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long IsAliveLong(ulong* mask, int i)
        {
            return (long)((mask[i >> 6] >> (i & 63)) & 1UL);
        }

        /// <summary>
        /// 提取第 i 位的 alive 值：alive 返回 1，dead 返回 0（int 版本）。
        /// 适用于与 int 类型数据直接相乘或作为条件判断（== 0 跳过已销毁实体）。
        /// Burst 内联为 2 条指令：shr + and。
        /// </summary>
        /// <param name="mask">AliveMask 位图起始指针。</param>
        /// <param name="i">实体在 Chunk 内的槽位索引。</param>
        /// <returns>1（存活）或 0（已销毁）。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int IsAliveInt(ulong* mask, int i)
        {
            return (int)((mask[i >> 6] >> (i & 63)) & 1UL);
        }

        /// <summary>
        /// 提取第 i 位的 alive 值：alive 返回 1.0f，dead 返回 0.0f。
        /// 适用于与 float 类型数据（如位置、速度、物理量）直接相乘的无分支 SIMD 向量化计算。
        /// Burst 编译后为：shr + and + int-to-float 转换（3~4 条指令）。
        /// </summary>
        /// <param name="mask">AliveMask 位图起始指针。</param>
        /// <param name="i">实体在 Chunk 内的槽位索引。</param>
        /// <returns>1.0f（存活）或 0.0f（已销毁）。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float IsAliveFloat(ulong* mask, int i)
        {
            return (float)((mask[i >> 6] >> (i & 63)) & 1UL);
        }

        /// <summary>
        /// 提取第 i 位的 alive 值：alive 返回 1L，dead 返回 0L（旧版兼容别名）。
        /// 功能与 <see cref="IsAliveLong"/> 完全一致，保留以兼容已有调用方。
        /// </summary>
        /// <param name="mask">AliveMask 位图起始指针。</param>
        /// <param name="i">实体在 Chunk 内的槽位索引。</param>
        /// <returns>1L（存活）或 0L（已销毁）。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long IsAlive(ulong* mask, int i)
        {
            return (long)((mask[i >> 6] >> (i & 63)) & 1UL);
        }

        // ─────────── Chunk 级全量存活判断 ───────────

        /// <summary>
        /// O(1) 快速判断 Chunk 中是否所有槽位（0 ~ HighWaterMark-1）均为存活。
        /// 原理：若 AliveCount == HighWaterMark，则不存在任何已销毁的空洞。
        /// 适用于 Job 中对全存活 Chunk 走快速路径（跳过逐实体 alive 检查）。
        /// </summary>
        /// <param name="chunkInfo">Query 收集到的 Chunk 迭代信息。</param>
        /// <returns>true 表示 Chunk 内所有已分配槽位均存活，false 表示存在空洞。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsAllAlive(in GatheredChunkInfo chunkInfo)
        {
            return chunkInfo.AliveCount == chunkInfo.HighWaterMark;
        }

        /// <summary>
        /// 通过扫描 AliveMask 位图判断 [0, highWaterMark) 范围内是否所有位均为 1。
        /// 当无法获取 AliveCount 时使用此方法（如仅有 mask 指针和 hwm 的场景）。
        /// 逐 word 检查：完整 word 必须全 1（== ~0UL），末尾不完整 word 检查有效位全 1。
        /// </summary>
        /// <param name="mask">AliveMask 位图起始指针。</param>
        /// <param name="highWaterMark">已使用过的最高槽位+1（循环上界）。</param>
        /// <returns>true 表示所有 [0, highWaterMark) 位均为 1，false 表示存在空洞。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsAllAliveMask(ulong* mask, int highWaterMark)
        {
            if (highWaterMark <= 0) return true;

            int fullWords = highWaterMark >> 6;
            int tailBits = highWaterMark & 63;

            for (int w = 0; w < fullWords; w++)
            {
                if (mask[w] != ~0UL) return false;
            }

            if (tailBits > 0)
            {
                ulong tailMask = (1UL << tailBits) - 1UL;
                if ((mask[fullWords] & tailMask) != tailMask) return false;
            }

            return true;
        }
    }

    /// <summary>
    /// 通用位图工具集（Burst 友好）。支持 ulong*（64-bit word）和 uint*（32-bit word）位图。
    /// 提供逐位提取（long / int / float）和全位检测方法，与 <see cref="AliveMaskUtil"/> 功能对等但命名更通用。
    /// 可用于 AliveMask、SleepMask 或任何以 ulong*/uint* 存储的位图。
    /// </summary>
    public static unsafe class BitMaskUtil
    {
        // ─────────── ulong* (64-bit word) 逐位提取 ───────────

        /// <summary>
        /// 从 64-bit word 位图中提取第 i 位，返回 long（0L 或 1L）。
        /// </summary>
        /// <param name="mask">位图起始指针（ulong 数组）。</param>
        /// <param name="i">位索引。</param>
        /// <returns>1L（置位）或 0L（未置位）。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long GetBitLong(ulong* mask, int i)
        {
            return (long)((mask[i >> 6] >> (i & 63)) & 1UL);
        }

        /// <summary>
        /// 从 64-bit word 位图中提取第 i 位，返回 int（0 或 1）。
        /// </summary>
        /// <param name="mask">位图起始指针（ulong 数组）。</param>
        /// <param name="i">位索引。</param>
        /// <returns>1（置位）或 0（未置位）。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetBitInt(ulong* mask, int i)
        {
            return (int)((mask[i >> 6] >> (i & 63)) & 1UL);
        }

        /// <summary>
        /// 从 64-bit word 位图中提取第 i 位，返回 float（0.0f 或 1.0f）。
        /// </summary>
        /// <param name="mask">位图起始指针（ulong 数组）。</param>
        /// <param name="i">位索引。</param>
        /// <returns>1.0f（置位）或 0.0f（未置位）。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetBitFloat(ulong* mask, int i)
        {
            return (float)((mask[i >> 6] >> (i & 63)) & 1UL);
        }

        // ─────────── uint* (32-bit word) 逐位提取 ───────────

        /// <summary>
        /// 从 32-bit word 位图中提取第 i 位，返回int（0 或 1）。
        /// </summary>
        /// <param name="mask">位图起始指针（uint 数组）。</param>
        /// <param name="i">位索引。</param>
        /// <returns>1（置位）或 0（未置位）。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetBitInt(uint* mask, int i)
        {
            return (int)((mask[i >> 5] >> (i & 31)) & 1u);
        }

        /// <summary>
        /// 从 32-bit word 位图中提取第 i 位，返回 float（0.0f 或 1.0f）。
        /// </summary>
        /// <param name="mask">位图起始指针（uint 数组）。</param>
        /// <param name="i">位索引。</param>
        /// <returns>1.0f（置位）或 0.0f（未置位）。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetBitFloat(uint* mask, int i)
        {
            return (float)((mask[i >> 5] >> (i & 31)) & 1u);
        }

        /// <summary>
        /// 从 32-bit word 位图中提取第 i 位，返回 long（0L 或 1L）。
        /// </summary>
        /// <param name="mask">位图起始指针（uint 数组）。</param>
        /// <param name="i">位索引。</param>
        /// <returns>1L（置位）或 0L（未置位）。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long GetBitLong(uint* mask, int i)
        {
            return (long)((mask[i >> 5] >> (i & 31)) & 1u);
        }

        // ─────────── 全位检测 ───────────

        /// <summary>
        /// 判断 64-bit word 位图 [0, bitCount) 范围内是否所有位均为 1。
        /// </summary>
        /// <param name="mask">位图起始指针（ulong 数组）。</param>
        /// <param name="bitCount">需要检测的位数量。</param>
        /// <returns>true 表示所有位均为 1。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool AreAllSet(ulong* mask, int bitCount)
        {
            if (bitCount <= 0) return true;

            int fullWords = bitCount >> 6;
            int tailBits = bitCount & 63;

            for (int w = 0; w < fullWords; w++)
            {
                if (mask[w] != ~0UL) return false;
            }

            if (tailBits > 0)
            {
                ulong tailMask = (1UL << tailBits) - 1UL;
                if ((mask[fullWords] & tailMask) != tailMask) return false;
            }

            return true;
        }

        /// <summary>
        /// 判断 32-bit word 位图 [0, bitCount) 范围内是否所有位均为 1。
        /// </summary>
        /// <param name="mask">位图起始指针（uint 数组）。</param>
        /// <param name="bitCount">需要检测的位数量。</param>
        /// <returns>true 表示所有位均为 1。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool AreAllSet(uint* mask, int bitCount)
        {
            if (bitCount <= 0) return true;

            int fullWords = bitCount >> 5;
            int tailBits = bitCount & 31;

            for (int w = 0; w < fullWords; w++)
            {
                if (mask[w] != ~0u) return false;
            }

            if (tailBits > 0)
            {
                uint tailMask = (1u << tailBits) - 1u;
                if ((mask[fullWords] & tailMask) != tailMask) return false;
            }

            return true;
        }

        /// <summary>
        /// 判断 64-bit word 位图 [0, bitCount) 范围内是否所有位均为 0。
        /// </summary>
        /// <param name="mask">位图起始指针（ulong 数组）。</param>
        /// <param name="bitCount">需要检测的位数量。</param>
        /// <returns>true 表示所有位均为 0。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool AreAllClear(ulong* mask, int bitCount)
        {
            if (bitCount <= 0) return true;

            int fullWords = bitCount >> 6;
            int tailBits = bitCount & 63;

            for (int w = 0; w < fullWords; w++)
            {
                if (mask[w] != 0UL) return false;
            }

            if (tailBits > 0)
            {
                ulong tailMask = (1UL << tailBits) - 1UL;
                if ((mask[fullWords] & tailMask) != 0UL) return false;
            }

            return true;
        }

        /// <summary>
        /// 判断 32-bit word 位图 [0, bitCount) 范围内是否所有位均为 0。
        /// </summary>
        /// <param name="mask">位图起始指针（uint 数组）。</param>
        /// <param name="bitCount">需要检测的位数量。</param>
        /// <returns>true 表示所有位均为 0。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool AreAllClear(uint* mask, int bitCount)
        {
            if (bitCount <= 0) return true;

            int fullWords = bitCount >> 5;
            int tailBits = bitCount & 31;

            for (int w = 0; w < fullWords; w++)
            {
                if (mask[w] != 0u) return false;
            }

            if (tailBits > 0)
            {
                uint tailMask = (1u << tailBits) - 1u;
                if ((mask[fullWords] & tailMask) != 0u) return false;
            }

            return true;
        }
    }
}
