using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace CustomECS
{
    /// <summary>
    /// 紧凑 4 字节 Entity 句柄: [Version:8 | Index:24]。
    /// Index=0 保留为 Null, 因此有效 Index 范围为 [1, 2^24-1]。
    /// Version 8-bit 每次回收 +1 并 wrap around，用于检测 ABA（stale handle）。
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 4)]
    public readonly struct EcsEntity : IEquatable<EcsEntity>
    {
        /// <summary>
        /// 打包后的 32 位值 (version<<24) | (index & 0xFFFFFF)。
        /// </summary>
        [FieldOffset(0)] public readonly int Packed;

        /// <summary>
        /// 构造函数。使用 index 和 version 打包生成紧凑的 4 字节句柄。
        /// </summary>
        /// <param name="index">[0, 2^24) 范围的实体 slot 索引。</param>
        /// <param name="version">[0, 256) 范围的版本号，用于 ABA 检测。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EcsEntity(int index, int version)
        {
            Packed = ((version & 0xFF) << 24) | (index & 0x00FFFFFF);
        }

        /// <summary>
        /// 提取 entity 的 24 位索引部分。
        /// </summary>
        public int Index
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Packed & 0x00FFFFFF;
        }

        /// <summary>
        /// 提取 entity 的 8 位版本号部分。
        /// </summary>
        public int Version
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (int)((uint)Packed >> 24) & 0xFF;
        }

        /// <summary>
        /// Null 哨兵值 (Index=0, Version=0)。
        /// </summary>
        public static readonly EcsEntity Null = default;

        /// <summary>
        /// 是否为 Null 句柄 (Packed==0)。一条指令判定。
        /// </summary>
        public bool IsNull
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Packed == 0;
        }

        /// <summary>
        /// 等值比较：比较 packed 值是否相同。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(EcsEntity other) => Packed == other.Packed;

        /// <summary>
        /// 与 object 的等值比较。
        /// </summary>
        public override bool Equals(object obj) => obj is EcsEntity other && Equals(other);

        /// <summary>
        /// 哈希值直接返回 packed 整型。
        /// </summary>
        public override int GetHashCode() => Packed;

        /// <summary>
        /// 调试用字符串表示：Entity(Index:Version)。
        /// </summary>
        public override string ToString() => $"Entity({Index}:{Version})";

        /// <summary>
        /// == 运算符：packed 相等即相等。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(EcsEntity a, EcsEntity b) => a.Packed == b.Packed;

        /// <summary>
        /// != 运算符：packed 不等即不等。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(EcsEntity a, EcsEntity b) => a.Packed != b.Packed;
    }
}
