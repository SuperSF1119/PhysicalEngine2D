using System;
using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace CustomECS
{
    /// <summary>
    /// 256-bit 定长位集，表示 Archetype 的组件组成。
    /// 由 4 个 ulong 字段直接组成，便于 Burst 向量化和散列。
    /// </summary>
    public struct ArchetypeSignature : IEquatable<ArchetypeSignature>
    {
        /// <summary>第 0 段：bits [0,64)。</summary>
        public ulong B0;
        /// <summary>第 1 段：bits [64,128)。</summary>
        public ulong B1;
        /// <summary>第 2 段：bits [128,192)。</summary>
        public ulong B2;
        /// <summary>第 3 段：bits [192,256)。</summary>
        public ulong B3;

        /// <summary>
        /// 将 [0,256) 范围内指定位置 1（表示拥有该组件）。
        /// </summary>
        /// <param name="bit">位索引 [0,256)。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int bit)
        {
            int block = bit >> 6;
            ulong mask = 1UL << (bit & 63);
            switch (block)
            {
                case 0: B0 |= mask; break;
                case 1: B1 |= mask; break;
                case 2: B2 |= mask; break;
                case 3: B3 |= mask; break;
            }
        }

        /// <summary>
        /// 将 [0,256) 范围内指定位置 0（表示移除该组件）。
        /// </summary>
        /// <param name="bit">位索引 [0,256)。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear(int bit)
        {
            int block = bit >> 6;
            ulong mask = 1UL << (bit & 63);
            switch (block)
            {
                case 0: B0 &= ~mask; break;
                case 1: B1 &= ~mask; break;
                case 2: B2 &= ~mask; break;
                case 3: B3 &= ~mask; break;
            }
        }

        /// <summary>
        /// 判定指定位是否为 1。
        /// </summary>
        /// <param name="bit">位索引 [0,256)。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Has(int bit)
        {
            int block = bit >> 6;
            ulong mask = 1UL << (bit & 63);
            switch (block)
            {
                case 0: return (B0 & mask) != 0;
                case 1: return (B1 & mask) != 0;
                case 2: return (B2 & mask) != 0;
                case 3: return (B3 & mask) != 0;
                default: return false;
            }
        }

        /// <summary>
        /// 判定当前签名是否包含 required 中所有置位的 bit。用于 Query.WithAll 匹配。
        /// </summary>
        /// <param name="required">必须全部包含的位集。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool ContainsAll(in ArchetypeSignature required)
        {
            return (B0 & required.B0) == required.B0
                && (B1 & required.B1) == required.B1
                && (B2 & required.B2) == required.B2
                && (B3 & required.B3) == required.B3;
        }

        /// <summary>
        /// 判定当前签名是否不包含 excluded 中任何置位的 bit。用于 Query.WithNone 匹配。
        /// </summary>
        /// <param name="excluded">必须全部不包含的位集。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool ContainsNone(in ArchetypeSignature excluded)
        {
            return (B0 & excluded.B0) == 0
                && (B1 & excluded.B1) == 0
                && (B2 & excluded.B2) == 0
                && (B3 & excluded.B3) == 0;
        }

        /// <summary>
        /// 返回当前签名和 other 的按位或。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ArchetypeSignature Union(in ArchetypeSignature other)
        {
            return new ArchetypeSignature
            {
                B0 = B0 | other.B0,
                B1 = B1 | other.B1,
                B2 = B2 | other.B2,
                B3 = B3 | other.B3,
            };
        }

        /// <summary>
        /// 返回当前签名和 other 的差集（当前 AND NOT other）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ArchetypeSignature Except(in ArchetypeSignature other)
        {
            return new ArchetypeSignature
            {
                B0 = B0 & ~other.B0,
                B1 = B1 & ~other.B1,
                B2 = B2 & ~other.B2,
                B3 = B3 & ~other.B3,
            };
        }

        /// <summary>
        /// 返回置位 bit 的总数 (Hamming weight)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int PopCount()
        {
            return math.countbits(B0) + math.countbits(B1) + math.countbits(B2) + math.countbits(B3);
        }

        /// <summary>
        /// 从 B0 低位开始查找第一个置位的 bit；若全为 0 返回 -1。
        /// </summary>
        public int FirstSetBit()
        {
            if (B0 != 0) return math.tzcnt(B0);
            if (B1 != 0) return 64 + math.tzcnt(B1);
            if (B2 != 0) return 128 + math.tzcnt(B2);
            if (B3 != 0) return 192 + math.tzcnt(B3);
            return -1;
        }

        /// <summary>
        /// 获取 bit 迭代器，支持 foreach 遍历所有置位的 bit。
        /// </summary>
        public BitIterator GetEnumerator() => new BitIterator(this);

        /// <summary>
        /// 等值比较：4 个 ulong 完全相等。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(ArchetypeSignature other)
        {
            return B0 == other.B0 && B1 == other.B1 && B2 == other.B2 && B3 == other.B3;
        }

        /// <summary>
        /// 与 object 的等值比较。
        /// </summary>
        public override bool Equals(object obj) => obj is ArchetypeSignature other && Equals(other);

        /// <summary>
        /// 使用黄金比例乘法散列 + XOR 折叠。比简单异或分布更均匀。
        /// </summary>
        public override int GetHashCode()
        {
            ulong h = B0 * 0x9E3779B97F4A7C15UL;
            h ^= B1 * 0x517CC1B727220A95UL;
            h ^= B2 * 0x6C62272E07BB0142UL;
            h ^= B3 * 0x62B821756295C58DUL;
            return (int)(h ^ (h >> 32));
        }

        /// <summary>
        /// == 运算符。
        /// </summary>
        public static bool operator ==(ArchetypeSignature a, ArchetypeSignature b) => a.Equals(b);

        /// <summary>
        /// != 运算符。
        /// </summary>
        public static bool operator !=(ArchetypeSignature a, ArchetypeSignature b) => !a.Equals(b);

        /// <summary>
        /// 调试用字符串，按十六进制输出 4 段。
        /// </summary>
        public override string ToString() => $"Sig({B3:X16}:{B2:X16}:{B1:X16}:{B0:X16})";

        /// <summary>
        /// 静态工厂：从一组 bit index 构造签名。
        /// </summary>
        /// <param name="bitIndices">要置位的 bit 数组。</param>
        public static ArchetypeSignature Create(params int[] bitIndices)
        {
            var sig = new ArchetypeSignature();
            if (bitIndices != null)
            {
                for (int i = 0; i < bitIndices.Length; i++)
                {
                    sig.Set(bitIndices[i]);
                }
            }
            return sig;
        }

        /// <summary>
        /// 便捷工厂：构造包含单个组件类型 T1 的签名。
        /// </summary>
        public static ArchetypeSignature Of<T1>()
            where T1 : unmanaged, IEcsComponent
        {
            var sig = new ArchetypeSignature();
            sig.Set(EcsComponentType<T1>.BitIndex);
            return sig;
        }

        /// <summary>
        /// 便捷工厂：构造包含 T1、T2 两种组件类型的签名。
        /// </summary>
        public static ArchetypeSignature Of<T1, T2>()
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
        {
            var sig = new ArchetypeSignature();
            sig.Set(EcsComponentType<T1>.BitIndex);
            sig.Set(EcsComponentType<T2>.BitIndex);
            return sig;
        }

        /// <summary>
        /// 便捷工厂：构造包含 T1-T3 三种组件类型的签名。
        /// </summary>
        public static ArchetypeSignature Of<T1, T2, T3>()
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
            where T3 : unmanaged, IEcsComponent
        {
            var sig = new ArchetypeSignature();
            sig.Set(EcsComponentType<T1>.BitIndex);
            sig.Set(EcsComponentType<T2>.BitIndex);
            sig.Set(EcsComponentType<T3>.BitIndex);
            return sig;
        }

        /// <summary>
        /// 便捷工厂：构造包含 T1-T4 四种组件类型的签名。
        /// </summary>
        public static ArchetypeSignature Of<T1, T2, T3, T4>()
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
            where T3 : unmanaged, IEcsComponent
            where T4 : unmanaged, IEcsComponent
        {
            var sig = new ArchetypeSignature();
            sig.Set(EcsComponentType<T1>.BitIndex);
            sig.Set(EcsComponentType<T2>.BitIndex);
            sig.Set(EcsComponentType<T3>.BitIndex);
            sig.Set(EcsComponentType<T4>.BitIndex);
            return sig;
        }

        /// <summary>
        /// 便捷工厂：构造包含 T1-T5 五种组件类型的签名。
        /// </summary>
        public static ArchetypeSignature Of<T1, T2, T3, T4, T5>()
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
            where T3 : unmanaged, IEcsComponent
            where T4 : unmanaged, IEcsComponent
            where T5 : unmanaged, IEcsComponent
        {
            var sig = new ArchetypeSignature();
            sig.Set(EcsComponentType<T1>.BitIndex);
            sig.Set(EcsComponentType<T2>.BitIndex);
            sig.Set(EcsComponentType<T3>.BitIndex);
            sig.Set(EcsComponentType<T4>.BitIndex);
            sig.Set(EcsComponentType<T5>.BitIndex);
            return sig;
        }

        /// <summary>
        /// 便捷工厂：构造包含 T1-T6 六种组件类型的签名。
        /// </summary>
        public static ArchetypeSignature Of<T1, T2, T3, T4, T5, T6>()
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
            where T3 : unmanaged, IEcsComponent
            where T4 : unmanaged, IEcsComponent
            where T5 : unmanaged, IEcsComponent
            where T6 : unmanaged, IEcsComponent
        {
            var sig = new ArchetypeSignature();
            sig.Set(EcsComponentType<T1>.BitIndex);
            sig.Set(EcsComponentType<T2>.BitIndex);
            sig.Set(EcsComponentType<T3>.BitIndex);
            sig.Set(EcsComponentType<T4>.BitIndex);
            sig.Set(EcsComponentType<T5>.BitIndex);
            sig.Set(EcsComponentType<T6>.BitIndex);
            return sig;
        }

        /// <summary>
        /// 便捷工厂：构造包含 T1-T7 七种组件类型的签名。
        /// </summary>
        public static ArchetypeSignature Of<T1, T2, T3, T4, T5, T6, T7>()
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
            where T3 : unmanaged, IEcsComponent
            where T4 : unmanaged, IEcsComponent
            where T5 : unmanaged, IEcsComponent
            where T6 : unmanaged, IEcsComponent
            where T7 : unmanaged, IEcsComponent
        {
            var sig = new ArchetypeSignature();
            sig.Set(EcsComponentType<T1>.BitIndex);
            sig.Set(EcsComponentType<T2>.BitIndex);
            sig.Set(EcsComponentType<T3>.BitIndex);
            sig.Set(EcsComponentType<T4>.BitIndex);
            sig.Set(EcsComponentType<T5>.BitIndex);
            sig.Set(EcsComponentType<T6>.BitIndex);
            sig.Set(EcsComponentType<T7>.BitIndex);
            return sig;
        }

        /// <summary>
        /// 便捷工厂：构造包含 T1-T8 八种组件类型的签名。
        /// </summary>
        public static ArchetypeSignature Of<T1, T2, T3, T4, T5, T6, T7, T8>()
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
            where T3 : unmanaged, IEcsComponent
            where T4 : unmanaged, IEcsComponent
            where T5 : unmanaged, IEcsComponent
            where T6 : unmanaged, IEcsComponent
            where T7 : unmanaged, IEcsComponent
            where T8 : unmanaged, IEcsComponent
        {
            var sig = new ArchetypeSignature();
            sig.Set(EcsComponentType<T1>.BitIndex);
            sig.Set(EcsComponentType<T2>.BitIndex);
            sig.Set(EcsComponentType<T3>.BitIndex);
            sig.Set(EcsComponentType<T4>.BitIndex);
            sig.Set(EcsComponentType<T5>.BitIndex);
            sig.Set(EcsComponentType<T6>.BitIndex);
            sig.Set(EcsComponentType<T7>.BitIndex);
            sig.Set(EcsComponentType<T8>.BitIndex);
            return sig;
        }
    }

    /// <summary>
    /// 位迭代器：按升序遍历 <see cref="ArchetypeSignature"/> 中所有置位的 bit 索引。
    /// 用于 Archetype 初始化时逐个遍历组件计算偏移。
    /// </summary>
    public struct BitIterator
    {
        private ArchetypeSignature _sig;
        private int _current;

        /// <summary>
        /// 构造函数：从签名创建迭代器，初始 current = -1。
        /// </summary>
        internal BitIterator(ArchetypeSignature sig)
        {
            _sig = sig;
            _current = -1;
        }

        /// <summary>
        /// 当前迭代到的 bit 索引。在 <see cref="MoveNext"/> 返回 true 后有效。
        /// </summary>
        public int Current => _current;

        /// <summary>
        /// 前进至下一个置位 bit。无更多则返回 false。
        /// </summary>
        public bool MoveNext()
        {
            int next = _current + 1;
            while (next < 256)
            {
                int block = next >> 6;
                int bitInBlock = next & 63;
                ulong word = GetBlock(block);
                ulong masked = word & (~0UL << bitInBlock);
                if (masked != 0)
                {
                    int tz = math.tzcnt(masked);
                    _current = (block << 6) | tz;
                    return true;
                }
                next = (block + 1) << 6;
            }
            _current = 256;
            return false;
        }

        /// <summary>
        /// 内部辅助：按 block 索引 [0,3] 返回对应的 ulong 段。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private ulong GetBlock(int block)
        {
            switch (block)
            {
                case 0: return _sig.B0;
                case 1: return _sig.B1;
                case 2: return _sig.B2;
                case 3: return _sig.B3;
                default: return 0UL;
            }
        }
    }
}
