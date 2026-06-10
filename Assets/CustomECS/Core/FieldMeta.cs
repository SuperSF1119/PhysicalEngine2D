namespace CustomECS
{
    /// <summary>
    /// 组件字段级元数据静态查找表。
    /// <para>
    /// 由 Source Generator 在 <c>[RuntimeInitializeOnLoadMethod]</c> 中填充。
    /// 运行时被 <see cref="Archetype"/>.Create（布局计算）以及
    /// <c>EcsWorld.SetComponent / ReadComponent</c>（scatter / gather）查询。
    /// </para>
    /// <para>
    /// 约定：<c>FieldCounts[bitIndex] == 0</c> 表示该组件为 AoS 布局（不拆解）；
    /// <c>&gt; 0</c> 表示 SoA 字段数量。
    /// </para>
    /// </summary>
    public static class FieldMeta
    {
        /// <summary>
        /// 按 bitIndex 索引。0 = AoS（不拆解），&gt;0 = 该组件被 [SoALayout] 标记的字段数量。
        /// </summary>
        public static readonly int[] FieldCounts = new int[256];

        /// <summary>
        /// 按 bitIndex 索引。<c>FieldSizes[bi][f]</c> 为第 f 个 SoA 字段的字节大小。
        /// AoS 组件此项为 null。
        /// </summary>
        public static readonly int[][] FieldSizes = new int[256][];

        /// <summary>
        /// 按 bitIndex 索引。<c>FieldOffsetsInStruct[bi][f]</c> 为第 f 个 SoA 字段在
        /// 原 struct 内的字节偏移（考虑编译器 padding）。
        /// 用于 <c>SetComponent</c> scatter 和 <c>ReadComponent</c> gather 时
        /// 从栈上结构体字节中正确定位每个字段。
        /// AoS 组件此项为 null。
        /// </summary>
        public static readonly int[][] FieldOffsetsInStruct = new int[256][];
    }
}
