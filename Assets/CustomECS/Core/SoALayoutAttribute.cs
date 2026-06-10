using System;

namespace CustomECS
{
    /// <summary>
    /// 标记组件字段使用 SoA（Structure of Arrays）布局。
    /// 被标记的字段在 Chunk 内按字段连续排列（stride = fieldSize），
    /// 而非按 entity 连续（stride = sizeof(T)）。
    /// <para>
    /// 所属 struct 必须声明为 <c>partial</c>，以便 Source Generator 生成
    /// <c>Ref</c> 包装器和 <c>Accessor</c> 等辅助类型。
    /// </para>
    /// <para>
    /// 示例：
    /// <code>
    /// public partial struct Position : IEcsComponent
    /// {
    ///     [SoALayout] public float x;
    ///     [SoALayout] public float y;
    ///     [SoALayout] public float z;
    /// }
    /// </code>
    /// </para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SoALayoutAttribute : Attribute { }
}
