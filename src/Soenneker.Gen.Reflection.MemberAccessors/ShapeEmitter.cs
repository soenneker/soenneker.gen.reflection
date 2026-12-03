using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ShapeEmitter
{
    internal static void Emit(StringBuilder output, ITypeSymbol type, Compilation compilation)
    {
        var array = type as IArrayTypeSymbol;
        var named = type as INamedTypeSymbol;
        EmitTraits(output, type);
        var args = new List<ITypeSymbol>();
        for (var enclosing = named; enclosing != null; enclosing = enclosing.ContainingType)
            args.InsertRange(0, enclosing.TypeArguments);

        string definition = named?.IsGenericType == true ? TypeOf(named.ConstructUnboundGenericType()) : "null";
        string nullable = named?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? TypeOf(named.TypeArguments[0]) : "null";

        if (named?.IsStatic != true && type.SpecialType != SpecialType.System_Void)
        {
            var testType = named?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? named.TypeArguments[0] : type;
            output.AppendLine($"            public override bool IsInstanceOfType(object? value) => value is {TypePlanEmitter.Name(testType)};");
            // Array creation puts the new dimension before any dimensions of the element type.
            var element = type;
            var dimensions = new StringBuilder();
            while (element is IArrayTypeSymbol inner)
            {
                dimensions.Append('[').Append(',', inner.Rank - 1).Append(']');
                element = inner.ElementType;
            }
            output.AppendLine($"            public override Array CreateArray(int length) => length >= 0 ? new {TypePlanEmitter.Name(element)}[length]{dimensions} : throw new global::System.ArgumentOutOfRangeException(nameof(length));");
        }

        var interfaces = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var implemented in type.AllInterfaces)
            interfaces.Add(implemented);
        // Array symbols expose their synthesized generic interfaces separately from System.Array's interfaces.
        if (array?.BaseType != null)
            foreach (var inherited in array.BaseType.AllInterfaces)
                interfaces.Add(inherited);
        var accessible = interfaces.Where(i => ReflectionSymbols.CanName(i, compilation)).ToArray();
        string baseType = type.BaseType != null && ReflectionSymbols.CanName(type.BaseType, compilation) ? TypeOf(type.BaseType) : "null";
        TypePlanEmitter.Holder(output, "GeneratedTypeShape", "Shape", $"new({baseType}, {TypeOf(array?.ElementType)}, {array?.Rank ?? 0}, {nullable}, {definition}, {Types(args)}, {Types(accessible)}, {(interfaces.Count == accessible.Length ? "true" : "false")})");
    }

    private static void EmitTraits(StringBuilder output, ITypeSymbol type)
    {
        var flags = new List<string>();
        if (type.TypeKind is TypeKind.Class or TypeKind.Delegate or TypeKind.Array) flags.Add("Class");
        if (type.TypeKind == TypeKind.Interface) flags.Add("Interface");
        if (type.IsValueType) flags.Add("ValueType");
        if (type.TypeKind == TypeKind.Enum) flags.Add("Enum");
        if (type.IsAbstract || type.TypeKind == TypeKind.Interface) flags.Add("Abstract");
        if (type.IsSealed || type is IArrayTypeSymbol || type.IsStatic) flags.Add("Sealed");
        if (type.IsStatic && !type.IsAbstract) flags.Add("Abstract");
        if (type is IArrayTypeSymbol) flags.Add("Array");
        if (type is INamedTypeSymbol { IsGenericType: true }) flags.Add("ConstructedGenericType");
        if (type.SpecialType is SpecialType.System_Boolean or SpecialType.System_Char or SpecialType.System_Byte or SpecialType.System_SByte
            or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32
            or SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Single or SpecialType.System_Double
            or SpecialType.System_IntPtr or SpecialType.System_UIntPtr)
            flags.Add("Primitive");
        string traits = flags.Count == 0 ? "GeneratedTypeTraits.None" : string.Join(" | ", flags.Select(f => "GeneratedTypeTraits." + f));
        output.AppendLine($"            public override GeneratedTypeTraits Traits => {traits};");

        var code = ((type as INamedTypeSymbol)?.EnumUnderlyingType ?? type).SpecialType switch
        {
            SpecialType.System_Boolean => "Boolean", SpecialType.System_Byte => "Byte", SpecialType.System_SByte => "SByte",
            SpecialType.System_Int16 => "Int16", SpecialType.System_UInt16 => "UInt16", SpecialType.System_Char => "Char",
            SpecialType.System_Int32 => "Int32", SpecialType.System_UInt32 => "UInt32",
            SpecialType.System_Int64 => "Int64", SpecialType.System_UInt64 => "UInt64",
            SpecialType.System_Single => "Single", SpecialType.System_Double => "Double", SpecialType.System_Decimal => "Decimal",
            SpecialType.System_DateTime => "DateTime", SpecialType.System_String => "String",
            _ when type.ToDisplayString() == "System.DBNull" && type.ContainingAssembly?.GetTypeByMetadataName("System.Object") != null => "DBNull",
            _ => "Object"
        };
        output.AppendLine($"            public override global::System.TypeCode TypeCode => global::System.TypeCode.{code};");
    }

    private static string TypeOf(ITypeSymbol? type) => type == null ? "null" : $"typeof({TypePlanEmitter.Name(type)})";

    private static string Types(IEnumerable<ITypeSymbol> types)
    {
        var values = types.Select(TypeOf).ToArray();
        return values.Length == 0 ? "Type.EmptyTypes" : $"new Type[] {{ {string.Join(", ", values)} }}";
    }

    internal static void EmitShapeOnly(StringBuilder output, ITypeSymbol type, Compilation compilation, int index)
    {
        output.AppendLine($"        private sealed class Plan{index} : GeneratedCompiledTypePlan {{");
        output.AppendLine($"            internal static readonly GeneratedTypePlan Value = new Plan{index}();");
        output.AppendLine($"            static Plan{index}() {{ }}");
        output.AppendLine($"            private Plan{index}() : base(typeof({TypePlanEmitter.Name(type)}), false) {{ }}");
        Emit(output, type, compilation);
        output.AppendLine("        }");
    }
}
