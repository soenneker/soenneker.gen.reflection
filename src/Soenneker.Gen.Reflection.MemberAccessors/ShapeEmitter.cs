using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ShapeEmitter
{
    internal static ITypeSymbol InnermostElement(IArrayTypeSymbol array)
    {
        var leaf = array.ElementType;
        while (leaf is IArrayTypeSymbol nested) leaf = nested.ElementType;
        return leaf;
    }

    internal static void Emit(StringBuilder output, ITypeSymbol type, Compilation compilation)
    {
        var array = type as IArrayTypeSymbol;
        var named = type as INamedTypeSymbol;
        EmitTraits(output, type);
        if (MemberAccessorsGenerator.DispatchArgument(type, compilation))
        {
            string closedType = TypePlanEmitter.Name(type);
            EmitVisit(output, "TryVisit", closedType);
            output.AppendLine("            public override bool TryVisit<TState, TResult>(IGeneratedTypeVisitor<TState, TResult> visitor, TState state, out TResult result) {");
            output.AppendLine("                if (visitor == null) throw new global::System.ArgumentNullException(nameof(visitor));");
            output.AppendLine($"                result = visitor.Visit<{closedType}>(state); return true; }}");
        }
        if (named?.TypeKind == TypeKind.Enum)
            EmitVisit(output, "TryVisitEnum", TypePlanEmitter.Name(named), visitorType: "IGeneratedEnumVisitor");
        if (named?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && MemberAccessorsGenerator.DispatchArgument(named.TypeArguments[0], compilation))
            EmitVisit(output, "TryVisitNullableUnderlyingType", TypePlanEmitter.Name(named.TypeArguments[0]), visitorType: "IGeneratedStructVisitor");
        if (array != null)
        {
            var leaf = InnermostElement(array);
            output.AppendLine("            public override bool TryGetInnermostArrayElement(out Type? element, out GeneratedTypeTraits traits) {");
            output.AppendLine($"                element = {TypeOf(leaf)}; traits = {Traits(leaf)}; return true; }}");
        }
        if (array != null && MemberAccessorsGenerator.DispatchArgument(array.ElementType, compilation))
            EmitVisit(output, "TryVisitElementType", TypePlanEmitter.Name(array.ElementType));
        if (named != null && ActivationEmitter.Creation(named, compilation) is { } creation)
            output.AppendLine($"            public override bool TryCreateInstance(out object? instance) {{ instance = {creation}; return true; }}");
        ConstructorSignatureEmitter.Emit(output, named, compilation);
        EmitGenericBaseArguments(output, named, compilation);
        EmitBaseVisitor(output, named, compilation);
        var args = GenericArguments(named);

        string definition = named?.IsGenericType == true ? TypeOf(named.ConstructUnboundGenericType()) : "null";
        if (args.Count is 1 or 2 && args.All(t => MemberAccessorsGenerator.DispatchArgument(t, compilation)))
        {
            string arguments = string.Join(", ", args.Select(TypePlanEmitter.Name));
            EmitVisit(output, "TryVisitGenericArguments", arguments, definition, args.Count == 2);
            output.AppendLine("            public override bool TryVisitGenericArguments<TResult>(IGeneratedGenericTypeVisitor<TResult> visitor, out TResult result) {");
            output.AppendLine("                if (visitor == null) throw new global::System.ArgumentNullException(nameof(visitor));");
            output.AppendLine($"                result = visitor.Visit<{arguments}>({definition}); return true; }}");
        }
        string nullable = named?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? TypeOf(named.TypeArguments[0]) : "null";

        if (named?.IsStatic != true && type.SpecialType != SpecialType.System_Void)
        {
            var testType = named?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? named.TypeArguments[0] : type;
            output.AppendLine($"            public override bool IsInstanceOfType(object? value) => value is {TypePlanEmitter.Name(testType)};");
            string create = ActivationEmitter.ArrayCreation(type, "length");
            output.AppendLine($"            public override Array CreateArray(int length) => length >= 0 ? {create} : throw new global::System.ArgumentOutOfRangeException(nameof(length));");
        }

        var interfaces = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var implemented in type.AllInterfaces)
            interfaces.Add(implemented);
        // Array symbols expose their synthesized generic interfaces separately from System.Array's interfaces.
        if (array?.BaseType != null)
            foreach (var inherited in array.BaseType.AllInterfaces)
                interfaces.Add(inherited);
        bool completeInterfaces = named != null && InterfaceQueryEmitter.CompleteHierarchy(named, compilation);
        if (completeInterfaces)
            output.AppendLine($"            public override int? InterfaceCount => {interfaces.Count};");
        EmitGenericInterfaceQuery(output, interfaces.OfType<INamedTypeSymbol>(), completeInterfaces, compilation);
        var names = interfaces.Select(i => i.MetadataName).Distinct(System.StringComparer.Ordinal)
            .OrderBy(name => name, System.StringComparer.Ordinal)
            .Select(name => SymbolDisplay.FormatLiteral(name, true)).ToArray();
        if (names.Length != 0 || completeInterfaces)
        {
            string miss = completeInterfaces ? "false" : "null";
            string result = names.Length == 0 ? miss : $"metadataName switch {{ {string.Join(" or ", names)} => true, _ => {miss} }}";
            output.AppendLine($"            public override bool? ImplementsInterfaceNamed(string metadataName) => {result};");
        }
        var accessible = interfaces.Where(i => ReflectionSymbols.CanName(i, compilation)).ToArray();
        EmitInterfaceVisitors(output, accessible.OfType<INamedTypeSymbol>(), compilation);
        if (accessible.Length != 0 || completeInterfaces)
        {
            output.AppendLine("            public override bool? ImplementsInterface(Type interfaceType) {");
            if (accessible.Length != 0)
                output.AppendLine("                if (" + string.Join(" || ", accessible.Select(i =>
                    $"object.ReferenceEquals(interfaceType, {TypeOf(i)})")) + ") return true;");
            output.AppendLine($"                return {(completeInterfaces && accessible.Length == interfaces.Count ? "false" : "null")}; }}");
        }
        // Another generator can add a base class to a partial class that currently derives from Object.
        bool partialBase = type.TypeKind == TypeKind.Class && type.BaseType?.SpecialType == SpecialType.System_Object &&
            type.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword));
        bool knownBase = !partialBase && (type.BaseType == null || ReflectionSymbols.CanName(type.BaseType, compilation));
        string baseType = knownBase ? TypeOf(type.BaseType) : $"{TypeOf(type)}.BaseType";
        if (knownBase) output.AppendLine($"            public override Type? BaseType => {baseType};");
        TypePlanEmitter.Holder(output, "GeneratedTypeShape", "Shape", $"new({baseType}, {TypeOf(array?.ElementType)}, {array?.Rank ?? 0}, {nullable}, {definition}, {Types(args)}, {Types(accessible)}, {(interfaces.Count == accessible.Length ? "true" : "false")})");
    }

    private static void EmitBaseVisitor(StringBuilder output, INamedTypeSymbol? type, Compilation compilation)
    {
        if (type?.BaseType is not { IsGenericType: true } parent || !ReflectionSymbols.CanName(parent, compilation)) return;
        var arguments = GenericArguments(parent);
        if (arguments.Count is not (1 or 2) || !arguments.All(t => MemberAccessorsGenerator.DispatchArgument(t, compilation))) return;
        bool onlyInherited = type.Interfaces.IsEmpty && type.DeclaringSyntaxReferences.Length != 0 &&
            !type.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax syntax && syntax.Modifiers.Any(SyntaxKind.PartialKeyword));
        output.AppendLine("            public override bool TryVisitBaseArguments<TResult>(bool inheritedInterfacesOnly, IGeneratedGenericTypeVisitor<TResult> visitor, out TResult result) {");
        output.AppendLine("                if (visitor == null) throw new global::System.ArgumentNullException(nameof(visitor));");
        if (!onlyInherited)
            output.AppendLine("                if (inheritedInterfacesOnly) { result = default!; return false; }");
        string types = string.Join(", ", arguments.Select(TypePlanEmitter.Name));
        output.AppendLine($"                result = visitor.Visit<{types}>({TypeOf(parent.ConstructUnboundGenericType())}); return true; }}");
    }

    private static void EmitInterfaceVisitors(StringBuilder output, IEnumerable<INamedTypeSymbol> interfaces, Compilation compilation)
    {
        var cases = new StringBuilder();
        foreach (var contract in interfaces)
        {
            if (!contract.IsGenericType) continue;
            var arguments = GenericArguments(contract);
            if (arguments.Count is not (1 or 2) || !arguments.All(t => MemberAccessorsGenerator.DispatchArgument(t, compilation))) continue;
            string types = string.Join(", ", arguments.Select(TypePlanEmitter.Name));
            cases.AppendLine($"                if (object.ReferenceEquals(interfaceType, {TypeOf(contract)})) {{ result = visitor.Visit<{types}>({TypeOf(contract.ConstructUnboundGenericType())}); return true; }}");
        }
        if (cases.Length == 0) return;
        output.AppendLine("            public override bool TryVisitInterfaceArguments<TResult>(Type interfaceType, IGeneratedGenericTypeVisitor<TResult> visitor, out TResult result) {");
        output.AppendLine("                if (visitor == null) throw new global::System.ArgumentNullException(nameof(visitor));");
        output.Append(cases).AppendLine("                result = default!; return false; }");
    }

    private static void EmitGenericInterfaceQuery(StringBuilder output, IEnumerable<INamedTypeSymbol> interfaces, bool complete, Compilation compilation)
    {
        var generic = interfaces.Where(i => i.IsGenericType).ToArray();
        if (!complete && generic.Length == 0) return;
        var visible = generic.Where(i => ReflectionSymbols.CanName(i, compilation)).ToArray();
        complete &= visible.Length == generic.Length;
        var checks = visible.Select(i => TypeOf(i.ConstructUnboundGenericType())).Distinct()
            .Select(definition => $"object.ReferenceEquals(genericTypeDefinition, {definition})");

        output.AppendLine("            public override bool? ImplementsGenericInterface(Type? genericTypeDefinition = null) {");
        if (generic.Length != 0)
            output.AppendLine("                if (" + string.Join(" || ", new[] { "genericTypeDefinition == null" }.Concat(checks)) + ") return true;");
        output.AppendLine($"                return {(complete ? "false" : "null")}; }}");
    }

    private static void EmitVisit(StringBuilder output, string method, string arguments, string? definition = null, bool pair = false, string? visitorType = null)
    {
        string selector = definition == null ? "" : "Type definition, ";
        string visitor = visitorType ?? (pair ? "IGeneratedTypePairVisitor" : "IGeneratedTypeVisitor");
        output.AppendLine($"            public override bool {method}<TResult>({selector}{visitor}<TResult> visitor, out TResult result) {{");
        output.AppendLine("                if (visitor == null) throw new global::System.ArgumentNullException(nameof(visitor));");
        if (definition != null)
            output.AppendLine($"                if (!object.ReferenceEquals(definition, {definition})) {{ result = default!; return false; }}");
        output.AppendLine($"                result = visitor.Visit<{arguments}>(); return true; }}");
    }

    internal static List<ITypeSymbol> GenericArguments(INamedTypeSymbol? type)
    {
        var arguments = new List<ITypeSymbol>();
        for (var enclosing = type; enclosing != null; enclosing = enclosing.ContainingType)
            arguments.InsertRange(0, enclosing.TypeArguments);
        return arguments;
    }

    private static void EmitGenericBaseArguments(StringBuilder output, INamedTypeSymbol? type, Compilation compilation)
    {
        var bases = new StringBuilder();
        var prefixes = new StringBuilder();
        bool complete = true;
        bool started = false;
        for (var current = type; current != null; current = current.BaseType)
        {
            // A later generator can supply the base class of a partial class at any depth.
            if (current.TypeKind == TypeKind.Class && current.BaseType?.SpecialType == SpecialType.System_Object &&
                current.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword)))
                complete = false;
            if (current.TypeKind == TypeKind.Error) complete = false;
            if (!current.IsGenericType) continue;
            bool accessible = ReflectionSymbols.CanName(current, compilation);
            string literal = SymbolDisplay.FormatLiteral(current.MetadataName, true);
            prefixes.AppendLine($"                if ({literal}.StartsWith(prefix, comparison)) {{ closedType = {(accessible ? TypeOf(current) : "null")}; return {(accessible ? "true" : "false")}; }}");
            if (!accessible)
            {
                complete = false;
                continue;
            }
            if (!started)
            {
                output.AppendLine("            public override bool TryGetGenericBaseArgument(Type genericTypeDefinition, int position, out Type? argument) {");
                started = true;
            }
            var arguments = GenericArguments(current);
            string definition = TypeOf(current.ConstructUnboundGenericType());
            bases.AppendLine($"                if (object.ReferenceEquals(genericTypeDefinition, {definition})) {{ closedType = {TypeOf(current)}; return true; }}");
            output.AppendLine($"                if (object.ReferenceEquals(genericTypeDefinition, {definition})) {{");
            output.AppendLine("                    argument = position switch {");
            for (int i = 0; i < arguments.Count; i++)
                output.AppendLine($"                        {i} => {TypeOf(arguments[i])},");
            output.AppendLine("                        _ => null }; return argument != null; }");
        }
        if (started) output.AppendLine("                argument = null; return false; }");
        output.AppendLine("            public override bool TryFindGenericBaseByNamePrefix(string prefix, global::System.StringComparison comparison, out Type? closedType) {");
        output.AppendLine("                if (prefix == null) throw new global::System.ArgumentNullException(nameof(prefix));");
        output.Append(prefixes);
        output.AppendLine($"                closedType = null; return {(complete ? "true" : "false")}; }}");
        output.AppendLine("            public override bool TryFindGenericBase(Type genericTypeDefinition, out Type? closedType) {");
        output.Append(bases);
        output.AppendLine($"                closedType = null; return {(complete ? "true" : "false")}; }}");
    }

    private static void EmitTraits(StringBuilder output, ITypeSymbol type)
    {
        output.AppendLine($"            public override GeneratedTypeTraits Traits => {Traits(type)};");
        output.AppendLine($"            public override global::System.TypeCode TypeCode => global::System.TypeCode.{TypeCodeName(type)};");
    }

    internal static string TypeCodeName(ITypeSymbol type) =>
        ((type as INamedTypeSymbol)?.EnumUnderlyingType ?? type).SpecialType switch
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

    internal static string Traits(ITypeSymbol type)
    {
        var flags = new List<string>();
        if (type.TypeKind is TypeKind.Class or TypeKind.Delegate or TypeKind.Array) flags.Add("Class");
        if (type.TypeKind == TypeKind.Interface) flags.Add("Interface");
        if (type.TypeKind == TypeKind.Delegate || type.SpecialType is SpecialType.System_Delegate or SpecialType.System_MulticastDelegate) flags.Add("Delegate");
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
        return flags.Count == 0 ? "GeneratedTypeTraits.None" : string.Join(" | ", flags.Select(f => "GeneratedTypeTraits." + f));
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
