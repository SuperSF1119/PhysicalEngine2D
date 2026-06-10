using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CustomECS.SourceGen
{
    /// <summary>
    /// Roslyn Source Generator：扫描所有实现 IEcsComponent 且包含 [SoALayout] 字段的 partial struct，
    /// 生成 FieldMeta 注册代码、T.Ref 包装器、T_Accessor 以及 EcsWorld 扩展方法。
    /// </summary>
    [Generator]
    public class SoALayoutGenerator : ISourceGenerator
    {
        /// <summary>
        /// 描述一个标记了 [SoALayout] 的字段。
        /// </summary>
        private struct FieldInfo
        {
            public string Name;
            public string TypeName;
            public int Size;
        }

        /// <summary>
        /// 描述一个含 [SoALayout] 字段的组件 struct。
        /// </summary>
        private struct ComponentInfo
        {
            public string Namespace;
            public string TypeName;
            public List<FieldInfo> Fields;
        }

        public void Initialize(GeneratorInitializationContext context)
        {
            context.RegisterForSyntaxNotifications(() => new SoASyntaxReceiver());
        }

        public void Execute(GeneratorExecutionContext context)
        {
            if (!(context.SyntaxReceiver is SoASyntaxReceiver receiver))
                return;

            var compilation = context.Compilation;
            var soaAttrSymbol = compilation.GetTypeByMetadataName("CustomECS.SoALayoutAttribute");
            var ecsCompSymbol = compilation.GetTypeByMetadataName("CustomECS.IEcsComponent");
            if (soaAttrSymbol == null || ecsCompSymbol == null)
                return;

            var components = new List<ComponentInfo>();

            foreach (var structDecl in receiver.CandidateStructs)
            {
                var model = compilation.GetSemanticModel(structDecl.SyntaxTree);
                var symbol = model.GetDeclaredSymbol(structDecl) as INamedTypeSymbol;
                if (symbol == null) continue;

                if (!symbol.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, ecsCompSymbol)))
                    continue;

                if (!structDecl.Modifiers.Any(SyntaxKind.PartialKeyword))
                    continue;

                var fields = new List<FieldInfo>();
                foreach (var member in symbol.GetMembers())
                {
                    if (!(member is IFieldSymbol field)) continue;
                    if (field.IsStatic || field.IsConst) continue;
                    bool hasSoA = field.GetAttributes().Any(a =>
                        SymbolEqualityComparer.Default.Equals(a.AttributeClass, soaAttrSymbol));
                    if (!hasSoA) continue;

                    int size = GetPrimitiveSize(field.Type);
                    if (size <= 0)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            new DiagnosticDescriptor(
                                "SOA001",
                                "Unsupported SoA field type",
                                "[SoALayout] field '{0}.{1}' has unsupported type '{2}'. Only float/int/byte/short/double/long/uint/ushort/ulong/sbyte are supported.",
                                "CustomECS.SoA",
                                DiagnosticSeverity.Error,
                                true),
                            field.Locations.FirstOrDefault(),
                            symbol.Name, field.Name, field.Type.ToDisplayString()));
                        continue;
                    }

                    fields.Add(new FieldInfo
                    {
                        Name = field.Name,
                        TypeName = field.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                        Size = size
                    });
                }

                if (fields.Count == 0) continue;

                components.Add(new ComponentInfo
                {
                    Namespace = symbol.ContainingNamespace?.IsGlobalNamespace == true
                        ? null
                        : symbol.ContainingNamespace?.ToDisplayString(),
                    TypeName = symbol.Name,
                    Fields = fields
                });
            }

            if (components.Count == 0) return;

            EmitFieldMetaRegistration(context, components);

            foreach (var comp in components)
            {
                EmitRefWrapper(context, comp);
                EmitAccessor(context, comp);
                EmitWorldExtensions(context, comp);
            }
        }

        /// <summary>
        /// 生成 FieldMetaRegistration.g.cs：在 RuntimeInitializeOnLoadMethod 中填充 FieldMeta 静态查找表。
        /// </summary>
        private static void EmitFieldMetaRegistration(GeneratorExecutionContext context, List<ComponentInfo> components)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("using UnityEngine;");
            sb.AppendLine("using Unity.Collections.LowLevel.Unsafe;");
            sb.AppendLine("using CustomECS;");
            sb.AppendLine();
            sb.AppendLine("namespace CustomECS.Generated");
            sb.AppendLine("{");
            sb.AppendLine("    /// <summary>");
            sb.AppendLine("    /// Source Generator 生成：在 Domain Reload 时填充 FieldMeta 静态查找表。");
            sb.AppendLine("    /// </summary>");
            sb.AppendLine("    internal static class FieldMetaRegistration");
            sb.AppendLine("    {");
            sb.AppendLine("        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]");
            sb.AppendLine("        static void Register()");
            sb.AppendLine("        {");
            sb.AppendLine("            int bi;");

            foreach (var comp in components)
            {
                string fullName = comp.Namespace != null ? $"{comp.Namespace}.{comp.TypeName}" : comp.TypeName;
                sb.AppendLine();
                sb.AppendLine($"            // --- {comp.TypeName} ---");
                sb.AppendLine($"            bi = EcsComponentType<{fullName}>.BitIndex;");
                sb.AppendLine($"            FieldMeta.FieldCounts[bi] = {comp.Fields.Count};");

                sb.Append($"            FieldMeta.FieldSizes[bi] = new int[] {{ ");
                sb.Append(string.Join(", ", comp.Fields.Select(f => f.Size.ToString())));
                sb.AppendLine(" };");

                sb.AppendLine($"            FieldMeta.FieldOffsetsInStruct[bi] = new int[]");
                sb.AppendLine("            {");
                for (int i = 0; i < comp.Fields.Count; i++)
                {
                    var f = comp.Fields[i];
                    string comma = i < comp.Fields.Count - 1 ? "," : "";
                    sb.AppendLine($"                UnsafeUtility.GetFieldOffset(typeof({fullName}).GetField(\"{f.Name}\")){comma}");
                }
                sb.AppendLine("            };");
            }

            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            context.AddSource("FieldMetaRegistration.g.cs",
                SourceText.From(sb.ToString(), Encoding.UTF8));
        }

        /// <summary>
        /// 生成 T.Ref：partial struct 内嵌套的 ref struct，通过指针运算提供对 SoA 字段的 ref 访问。
        /// </summary>
        private static void EmitRefWrapper(GeneratorExecutionContext context, ComponentInfo comp)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("using System.Runtime.CompilerServices;");
            sb.AppendLine();

            if (comp.Namespace != null)
            {
                sb.AppendLine($"namespace {comp.Namespace}");
                sb.AppendLine("{");
            }

            sb.AppendLine($"    public partial struct {comp.TypeName}");
            sb.AppendLine("    {");
            sb.AppendLine("        /// <summary>");
            sb.AppendLine($"        /// SoA 字段级引用包装器（Source Generator 生成）。");
            sb.AppendLine($"        /// 通过 <c>EcsWorld.Get{comp.TypeName}Ref(entity)</c> 获取，主线程使用。");
            sb.AppendLine("        /// </summary>");
            sb.AppendLine("        public unsafe ref struct Ref");
            sb.AppendLine("        {");
            sb.AppendLine("            private readonly byte* _base;");
            sb.AppendLine("            private readonly int* _fieldOffsets;");
            sb.AppendLine("            private readonly int _startFieldIndex;");
            sb.AppendLine("            private readonly int _slot;");
            sb.AppendLine("            private readonly int _cap;");
            sb.AppendLine();
            sb.AppendLine("            /// <summary>");
            sb.AppendLine("            /// 构造 Ref 包装器。basePtr = chunk 内首字段列起始，slot = entity 行号，cap = chunk 容量。");
            sb.AppendLine("            /// </summary>");
            sb.AppendLine("            [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            sb.AppendLine("            public Ref(byte* basePtr, int slot, int capacity)");
            sb.AppendLine("            {");
            sb.AppendLine("                _base = basePtr;");
            sb.AppendLine("                _fieldOffsets = null;");
            sb.AppendLine("                _startFieldIndex = 0;");
            sb.AppendLine("                _slot = slot;");
            sb.AppendLine("                _cap = capacity;");
            sb.AppendLine("            }");
            sb.AppendLine();
            sb.AppendLine("            [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            sb.AppendLine("            public Ref(byte* chunkBuffer, int* fieldOffsets, int startFieldIndex, int slot, int capacity)");
            sb.AppendLine("            {");
            sb.AppendLine("                _base = chunkBuffer;");
            sb.AppendLine("                _fieldOffsets = fieldOffsets;");
            sb.AppendLine("                _startFieldIndex = startFieldIndex;");
            sb.AppendLine("                _slot = slot;");
            sb.AppendLine("                _cap = capacity;");
            sb.AppendLine("            }");
            sb.AppendLine();
            sb.AppendLine("            [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            sb.AppendLine("            private int GetFieldOffset(int fieldIndex, int fallbackOffset)");
            sb.AppendLine("                => _fieldOffsets != null ? _fieldOffsets[_startFieldIndex + fieldIndex] : fallbackOffset;");
            sb.AppendLine();
            sb.AppendLine("            private const int SimdColumnAlign = 16;");
            sb.AppendLine("            private const int CacheLineBytes = 64;");
            sb.AppendLine();
            sb.AppendLine("            [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            sb.AppendLine("            private static int AlignSimdColumn(int value) => (value + SimdColumnAlign - 1) & ~(SimdColumnAlign - 1);");
            sb.AppendLine();
            sb.AppendLine("            [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            sb.AppendLine("            private static int AlignSoAFieldStart(int offset, int fieldIndex)");
            sb.AppendLine("            {");
            sb.AppendLine("                offset = AlignSimdColumn(offset);");
            sb.AppendLine("                int desiredPhase = (fieldIndex & 3) * SimdColumnAlign;");
            sb.AppendLine("                int currentPhase = offset & (CacheLineBytes - 1);");
            sb.AppendLine("                int delta = (desiredPhase - currentPhase) & (CacheLineBytes - 1);");
            sb.AppendLine("                return offset + delta;");
            sb.AppendLine("            }");
            sb.AppendLine();
            sb.AppendLine("            [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            sb.AppendLine("            private static int AdvanceAfterSoAField(int fieldStart, int byteCount, int nextFieldIndex)");
            sb.AppendLine("            {");
            sb.AppendLine("                int offset = fieldStart + byteCount;");
            sb.AppendLine("                offset = AlignSimdColumn(offset);");
            sb.AppendLine("                offset += CacheLineBytes;");
            sb.AppendLine("                return AlignSoAFieldStart(offset, nextFieldIndex);");
            sb.AppendLine("            }");

            for (int i = 0; i < comp.Fields.Count; i++)
            {
                var f = comp.Fields[i];
                string shortType = GetShortTypeName(f.TypeName);
                sb.AppendLine();
                sb.AppendLine($"            /// <summary>SoA 字段 {f.Name} 的引用。</summary>");
                sb.AppendLine($"            public ref {shortType} {f.Name}");
                sb.AppendLine("            {");
                sb.AppendLine("                [MethodImpl(MethodImplOptions.AggressiveInlining)]");

                string offsetExpr = BuildFieldOffsetExpr(comp.Fields, i);
                sb.AppendLine($"                get => ref *({shortType}*)(_base + GetFieldOffset({i}, {offsetExpr}) + _slot * {f.Size});");
                sb.AppendLine("            }");
            }

            sb.AppendLine();
            sb.AppendLine($"            /// <summary>从 SoA 字段 gather 出完整 {comp.TypeName} 值。</summary>");
            sb.AppendLine($"            public {comp.TypeName} Value");
            sb.AppendLine("            {");
            sb.AppendLine("                [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            sb.AppendLine("                get");
            sb.AppendLine("                {");
            sb.AppendLine($"                    var v = new {comp.TypeName}();");
            foreach (var f in comp.Fields)
                sb.AppendLine($"                    v.{f.Name} = {f.Name};");
            sb.AppendLine("                    return v;");
            sb.AppendLine("                }");
            sb.AppendLine("                [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            sb.AppendLine("                set");
            sb.AppendLine("                {");
            foreach (var f in comp.Fields)
                sb.AppendLine($"                    {f.Name} = value.{f.Name};");
            sb.AppendLine("                }");
            sb.AppendLine("            }");

            sb.AppendLine("        }");
            sb.AppendLine("    }");

            if (comp.Namespace != null)
                sb.AppendLine("}");

            context.AddSource($"{comp.TypeName}.Ref.g.cs",
                SourceText.From(sb.ToString(), Encoding.UTF8));
        }

        /// <summary>
        /// 生成 T_Accessor：Burst 兼容的 unsafe struct，每个 SoA 字段一个原生指针。
        /// </summary>
        private static void EmitAccessor(GeneratorExecutionContext context, ComponentInfo comp)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("using Unity.Collections.LowLevel.Unsafe;");
            sb.AppendLine();

            string ns = comp.Namespace ?? "CustomECS.Generated";
            sb.AppendLine($"namespace {ns}");
            sb.AppendLine("{");
            sb.AppendLine("    /// <summary>");
            sb.AppendLine($"    /// Burst 兼容的 SoA 字段直接指针（Source Generator 生成）。");
            sb.AppendLine($"    /// 在 IEcsJobChunk.Execute 中构造，提供 SIMD 友好的连续内存访问。");
            sb.AppendLine("    /// </summary>");
            sb.AppendLine($"    public unsafe struct {comp.TypeName}_Accessor");
            sb.AppendLine("    {");

            foreach (var f in comp.Fields)
            {
                string shortType = GetShortTypeName(f.TypeName);
                sb.AppendLine($"        /// <summary>字段 {f.Name} 列的起始指针。</summary>");
                sb.AppendLine($"        [NativeDisableUnsafePtrRestriction] public {shortType}* {f.Name};");
            }

            sb.AppendLine("    }");
            sb.AppendLine("}");

            context.AddSource($"{comp.TypeName}_Accessor.g.cs",
                SourceText.From(sb.ToString(), Encoding.UTF8));
        }

        /// <summary>
        /// 生成 EcsWorld 扩展方法：Get{T}Ref 和 Get{T}Accessor 辅助方法。
        /// </summary>
        private static void EmitWorldExtensions(GeneratorExecutionContext context, ComponentInfo comp)
        {
            string fullName = comp.Namespace != null ? $"{comp.Namespace}.{comp.TypeName}" : comp.TypeName;
            string ns = comp.Namespace ?? "CustomECS.Generated";

            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("using System.Runtime.CompilerServices;");
            sb.AppendLine("using CustomECS;");
            sb.AppendLine();
            sb.AppendLine($"namespace {ns}");
            sb.AppendLine("{");
            sb.AppendLine("    /// <summary>");
            sb.AppendLine($"    /// EcsWorld 扩展方法：便捷获取 {comp.TypeName} 的 SoA Ref 和 Accessor（Source Generator 生成）。");
            sb.AppendLine("    /// </summary>");
            sb.AppendLine($"    public static unsafe class {comp.TypeName}WorldExtensions");
            sb.AppendLine("    {");

            sb.AppendLine("        /// <summary>");
            sb.AppendLine($"        /// 获取 entity 的 {comp.TypeName} SoA Ref 包装器，可按字段读写。主线程使用。");
            sb.AppendLine("        /// </summary>");
            sb.AppendLine("        [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            sb.AppendLine($"        public static {fullName}.Ref Get{comp.TypeName}Ref(this EcsWorld world, EcsEntity entity)");
            sb.AppendLine("        {");
            sb.AppendLine($"            world.GetSoAInfo<{fullName}>(entity, out byte* chunkBuffer, out int* fieldOffsets, out int startFieldIndex, out int slot, out int cap);");
            sb.AppendLine($"            return new {fullName}.Ref(chunkBuffer, fieldOffsets, startFieldIndex, slot, cap);");
            sb.AppendLine("        }");

            sb.AppendLine();
            sb.AppendLine("        /// <summary>");
            sb.AppendLine($"        /// 从 Chunk 原始数据构造 {comp.TypeName}_Accessor（Burst 热路径使用）。");
            sb.AppendLine("        /// </summary>");
            sb.AppendLine("        /// <param name=\"chunkBuffer\">Chunk 缓冲区指针。</param>");
            sb.AppendLine("        /// <param name=\"fieldOffsets\">Archetype.FieldOffsets 指针。</param>");
            sb.AppendLine("        /// <param name=\"startFieldIndex\">该组件在 FieldOffsets 中的起始索引。</param>");
            sb.AppendLine("        [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            sb.AppendLine($"        public static {comp.TypeName}_Accessor Get{comp.TypeName}Accessor(");
            sb.AppendLine("            byte* chunkBuffer, int* fieldOffsets, int startFieldIndex)");
            sb.AppendLine("        {");
            sb.AppendLine($"            return new {comp.TypeName}_Accessor");
            sb.AppendLine("            {");
            for (int i = 0; i < comp.Fields.Count; i++)
            {
                var f = comp.Fields[i];
                string shortType = GetShortTypeName(f.TypeName);
                string comma = i < comp.Fields.Count - 1 ? "," : "";
                sb.AppendLine($"                {f.Name} = ({shortType}*)(chunkBuffer + fieldOffsets[startFieldIndex + {i}]){comma}");
            }
            sb.AppendLine("            };");
            sb.AppendLine("        }");

            sb.AppendLine("    }");
            sb.AppendLine("}");

            context.AddSource($"{comp.TypeName}WorldExtensions.g.cs",
                SourceText.From(sb.ToString(), Encoding.UTF8));
        }

        /// <summary>
        /// 构建第 fieldIndex 个字段相对于 _base 的字节偏移表达式。
        /// 每个前置字段贡献与 Archetype SoA 列布局一致的 SIMD/cache skew 步进。
        /// </summary>
        private static string BuildFieldOffsetExpr(List<FieldInfo> fields, int fieldIndex)
        {
            if (fieldIndex == 0)
                return "0";

            string expr = "0";
            for (int i = 0; i < fieldIndex; i++)
                expr = $"AdvanceAfterSoAField({expr}, _cap * {fields[i].Size}, {i + 1})";

            return expr;
        }

        /// <summary>
        /// 从完全限定类型名提取简短类型名（如 global::System.Single → float）。
        /// </summary>
        private static string GetShortTypeName(string fullyQualified)
        {
            switch (fullyQualified)
            {
                case "global::System.Single":
                case "float": return "float";
                case "global::System.Double":
                case "double": return "double";
                case "global::System.Int32":
                case "int": return "int";
                case "global::System.UInt32":
                case "uint": return "uint";
                case "global::System.Int16":
                case "short": return "short";
                case "global::System.UInt16":
                case "ushort": return "ushort";
                case "global::System.Int64":
                case "long": return "long";
                case "global::System.UInt64":
                case "ulong": return "ulong";
                case "global::System.Byte":
                case "byte": return "byte";
                case "global::System.SByte":
                case "sbyte": return "sbyte";
                default: return fullyQualified;
            }
        }

        /// <summary>
        /// 返回基本类型的字节大小；不支持的类型返回 -1。
        /// </summary>
        private static int GetPrimitiveSize(ITypeSymbol type)
        {
            switch (type.SpecialType)
            {
                case SpecialType.System_Single: return 4;
                case SpecialType.System_Double: return 8;
                case SpecialType.System_Int32: return 4;
                case SpecialType.System_UInt32: return 4;
                case SpecialType.System_Int16: return 2;
                case SpecialType.System_UInt16: return 2;
                case SpecialType.System_Int64: return 8;
                case SpecialType.System_UInt64: return 8;
                case SpecialType.System_Byte: return 1;
                case SpecialType.System_SByte: return 1;
                default: return -1;
            }
        }
    }

    /// <summary>
    /// 语法接收器：收集所有包含至少一个 [SoALayout] 属性字段的 struct 声明。
    /// </summary>
    internal class SoASyntaxReceiver : ISyntaxReceiver
    {
        /// <summary>
        /// 候选 struct 声明列表。
        /// </summary>
        public List<StructDeclarationSyntax> CandidateStructs { get; } = new List<StructDeclarationSyntax>();

        public void OnVisitSyntaxNode(SyntaxNode syntaxNode)
        {
            if (!(syntaxNode is StructDeclarationSyntax sds))
                return;

            foreach (var member in sds.Members)
            {
                if (!(member is FieldDeclarationSyntax fds))
                    continue;

                foreach (var attrList in fds.AttributeLists)
                {
                    foreach (var attr in attrList.Attributes)
                    {
                        string name = attr.Name.ToString();
                        if (name == "SoALayout" || name == "SoALayoutAttribute"
                            || name == "CustomECS.SoALayout" || name == "CustomECS.SoALayoutAttribute")
                        {
                            CandidateStructs.Add(sds);
                            return;
                        }
                    }
                }
            }
        }
    }
}
