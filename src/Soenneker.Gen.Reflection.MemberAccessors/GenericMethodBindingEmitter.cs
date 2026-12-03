using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class GenericMethodBindingEmitter
{
    internal static void Emit(StringBuilder output, INamedTypeSymbol type, List<IMethodSymbol> methods)
    {
        var observed = methods.Where(m => m.IsGenericMethod).ToArray();
        if (observed.Length == 0) return;
        var uniqueDefinitions = type.GetMembers().OfType<IMethodSymbol>()
            .Where(m => m.IsGenericMethod && m.DeclaredAccessibility == Accessibility.Public)
            .ToLookup(m => (m.MetadataName, m.IsStatic));
        var uniqueBindings = observed.Where(m => uniqueDefinitions[(m.MetadataName, m.IsStatic)].Count() == 1).ToArray();
        if (uniqueBindings.Length != 0)
        {
            output.AppendLine("            protected override GeneratedCall? BindGenericDefinition(string name, bool isStatic, Type[] arguments) {");
            foreach (var method in uniqueBindings)
            {
                string types = string.Join(" && ", method.TypeArguments.Select((t, i) => $"object.ReferenceEquals(arguments[{i}], typeof({TypePlanEmitter.Name(t)}))"));
                output.AppendLine($"                if (name == {SymbolDisplay.FormatLiteral(method.MetadataName, true)} && isStatic == {(method.IsStatic ? "true" : "false")} && arguments.Length == {method.Arity} && {types}) return MethodsTable.Items[{methods.IndexOf(method)}];");
            }
            output.AppendLine("                return null; }");
        }
        EmitOverloadedDefinitions(output, methods, observed, uniqueDefinitions);
        var tests = new List<string>();
        var returnBindings = new List<string>();
        var distinctBindings = new StringBuilder();
        foreach (var group in observed.GroupBy(m => (m.MetadataName, m.IsStatic, m.Arity)))
        {
            var definitions = type.GetMembers().OfType<IMethodSymbol>().Where(m =>
                m.MetadataName == group.Key.MetadataName && m.IsStatic == group.Key.IsStatic &&
                m.Arity == group.Key.Arity && m.DeclaredAccessibility == Accessibility.Public).ToArray();
            // A sole generic M<T> returning T exposes the closed argument through ReturnType.
            // Another generic arity with the same name could otherwise report the same return type.
            if (definitions.Length == 1 && group.Key.Arity == 1 &&
                SymbolEqualityComparer.Default.Equals(definitions[0].ReturnType, definitions[0].TypeParameters[0]) &&
                type.GetMembers().OfType<IMethodSymbol>().Count(m => m.IsGenericMethod && m.IsStatic == group.Key.IsStatic &&
                    m.MetadataName == group.Key.MetadataName && m.DeclaredAccessibility == Accessibility.Public) == 1)
            {
                foreach (var method in group)
                    returnBindings.Add($"if (name == {SymbolDisplay.FormatLiteral(group.Key.MetadataName, true)} && isStatic == {(group.Key.IsStatic ? "true" : "false")} && object.ReferenceEquals(returnType, typeof({TypePlanEmitter.Name(method.TypeArguments[0])}))) return MethodsTable.Items[{methods.IndexOf(method)}];");
                continue;
            }
            foreach (var closure in group.GroupBy(m => string.Join(" && ", m.TypeArguments.Select((t, i) =>
                         $"object.ReferenceEquals(arguments[{i}], typeof({TypePlanEmitter.Name(t)}))"))))
            {
                var emitted = new HashSet<IMethodSymbol>(closure.Select(m => m.OriginalDefinition), SymbolEqualityComparer.Default);
                if (definitions.Length == 0) continue;
                string guard = $"name == {SymbolDisplay.FormatLiteral(group.Key.MetadataName, true)} && isStatic == {(group.Key.IsStatic ? "true" : "false")} && arguments.Length == {group.Key.Arity} && {closure.Key}";
                if (definitions.All(m => emitted.Contains(m.OriginalDefinition)))
                {
                    tests.Add($"({guard})");
                    continue;
                }

                var distinct = closure.Where(m => definitions.All(d =>
                    SymbolEqualityComparer.Default.Equals(d.OriginalDefinition, m.OriginalDefinition) ||
                    DistinctSignature(m, d.Construct(m.TypeArguments.ToArray())))).ToArray();
                if (distinct.Length == 0) continue;
                distinctBindings.AppendLine($"                if ({guard}) {{");
                distinctBindings.AppendLine("                    var parameters = method.GetParameters();");
                foreach (var candidate in distinct)
                {
                    string item = $"MethodsTable.Items[{methods.IndexOf(candidate)}]";
                    distinctBindings.AppendLine($"                    if (MatchesDescriptor({item}, parameters)) return {item};");
                }
                distinctBindings.AppendLine("                }");
            }
        }
        if (distinctBindings.Length != 0)
        {
            output.AppendLine("            protected override GeneratedCall? BindDistinctGenericOverload(MethodInfo method, Type[] arguments) {");
            output.AppendLine("                string name = method.Name; bool isStatic = method.IsStatic;");
            output.Append(distinctBindings);
            output.AppendLine("                return null; }");
        }
        if (returnBindings.Count != 0)
        {
            output.AppendLine("            protected override GeneratedCall? BindGenericMethodByReturnType(string name, bool isStatic, Type returnType) {");
            foreach (var binding in returnBindings) output.AppendLine("                " + binding);
            output.AppendLine("                return null; }");
        }
        if (tests.Count != 0)
            output.AppendLine($"            protected override bool HasCompleteGenericMethodGroup(string name, bool isStatic, Type[] arguments) => {string.Join(" || ", tests)};");
    }

    private static void EmitOverloadedDefinitions(StringBuilder output, List<IMethodSymbol> methods, IMethodSymbol[] observed,
        ILookup<(string MetadataName, bool IsStatic), IMethodSymbol> definitions)
    {
        var body = new StringBuilder();
        int nextLocal = 0;
        foreach (var group in observed.GroupBy(m => (m.MetadataName, m.IsStatic, m.Arity)))
        {
            var byName = definitions[(group.Key.MetadataName, group.Key.IsStatic)].ToArray();
            if (byName.Length < 2) continue;
            var byArity = byName.Where(d => d.Arity == group.Key.Arity).ToArray();
            foreach (var closure in group.GroupBy(m => string.Join(" && ", m.TypeArguments.Select((t, i) =>
                         $"object.ReferenceEquals(arguments[{i}], typeof({TypePlanEmitter.Name(t)}))"))))
            {
                var bindings = new StringBuilder();
                bool needsParameters = false;
                foreach (var method in closure)
                {
                    var checks = DefinitionChecks(method, byArity, ref nextLocal);
                    if (checks == null) continue;
                    needsParameters |= checks.Count != 0;
                    string condition = checks.Count == 0 ? "" : $"if ({string.Join(" && ", checks.Distinct())}) ";
                    bindings.AppendLine($"                    {condition}return MethodsTable.Items[{methods.IndexOf(method)}];");
                }
                if (bindings.Length == 0) continue;
                string arity = byArity.Length == byName.Length ? "" : $" && definition.GetGenericArguments().Length == {group.Key.Arity}";
                body.AppendLine($"                if (definition.Name == {SymbolDisplay.FormatLiteral(group.Key.MetadataName, true)} && definition.IsStatic == {(group.Key.IsStatic ? "true" : "false")} && arguments.Length == {group.Key.Arity} && {closure.Key}{arity}) {{");
                if (needsParameters) body.AppendLine("                    var parameters = definition.GetParameters();");
                body.Append(bindings);
                body.AppendLine("                }");
            }
        }
        if (body.Length == 0) return;
        output.AppendLine("            protected override GeneratedCall? BindOverloadedGenericDefinition(MethodInfo definition, Type[] arguments) {");
        output.Append(body);
        output.AppendLine("                return null; }");
    }

    private static List<string>? DefinitionChecks(IMethodSymbol method, IMethodSymbol[] byArity, ref int nextLocal)
    {
        var checks = new List<string>();
        if (byArity.Any(other => other.Parameters.Length != method.Parameters.Length))
            checks.Add($"parameters.Length == {method.Parameters.Length}");

        foreach (var other in byArity)
        {
            if (other.Parameters.Length != method.Parameters.Length ||
                SymbolEqualityComparer.Default.Equals(method.OriginalDefinition, other.OriginalDefinition)) continue;
            if (!DistinctSignature(method, other.Construct(method.TypeArguments.ToArray()))) return null;
            string? difference = OpenParameterDifference(method.ConstructedFrom, other, ref nextLocal);
            if (difference == null) return null;
            checks.Add(difference);
        }
        return checks;
    }

    private static string? OpenParameterDifference(IMethodSymbol method, IMethodSymbol other, ref int nextLocal)
    {
        for (int i = 0; i < method.Parameters.Length; i++)
        {
            var parameter = method.Parameters[i];
            var rival = other.Parameters[i];
            if ((parameter.RefKind == RefKind.None) != (rival.RefKind == RefKind.None))
                return $"{(parameter.RefKind == RefKind.None ? "!" : "")}parameters[{i}].ParameterType.IsByRef";
            string type = $"parameters[{i}].ParameterType";
            bool byRef = parameter.RefKind != RefKind.None;
            string? check = TypeDifference(parameter.Type, rival.Type, byRef ? $"{type}.GetElementType()!" : type, ref nextLocal);
            if (check != null) return byRef ? $"{type}.IsByRef && {check}" : check;
        }
        return null;
    }

    // Every probe must also be safe for a third overload with a different shape.
    private static string? TypeDifference(ITypeSymbol type, ITypeSymbol rival, string value, ref int nextLocal)
    {
        bool open = ContainsTypeParameter(type);
        if (open != ContainsTypeParameter(rival))
            return $"{(open ? "" : "!")}{value}.ContainsGenericParameters";
        if (!open && DistinctType(type, rival))
            return $"object.ReferenceEquals({value}, typeof({TypePlanEmitter.Name(type)}))";

        if (type is ITypeParameterSymbol parameter)
        {
            if (rival is not ITypeParameterSymbol other) return $"{value}.IsGenericParameter";
            return parameter.Ordinal == other.Ordinal ? null :
                $"{value} is {{ IsGenericParameter: true, GenericParameterPosition: {parameter.Ordinal} }}";
        }
        if (type is IArrayTypeSymbol array)
        {
            if (rival is not IArrayTypeSymbol other) return $"{value}.IsArray";
            string local = $"array{nextLocal++}";
            string matchArray = $"{value} is {{ IsArray: true }} {local}";
            if (array.Rank != other.Rank) return $"{matchArray} && {local}.GetArrayRank() == {array.Rank}";
            string? element = TypeDifference(array.ElementType, other.ElementType, $"{local}.GetElementType()!", ref nextLocal);
            return element == null ? null : $"{matchArray} && {element}";
        }
        if (type is not INamedTypeSymbol { IsGenericType: true } named || named.IsTupleType) return null;
        string genericType = $"generic{nextLocal++}";
        string definition = $"object.ReferenceEquals({genericType}.GetGenericTypeDefinition(), typeof({TypePlanEmitter.Name(named.ConstructUnboundGenericType())}))";
        string match = $"{value} is {{ IsGenericType: true }} {genericType} && {definition}";
        if (rival is not INamedTypeSymbol { IsGenericType: true } generic) return match;
        if (generic.IsTupleType) return null;
        if (!SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, generic.OriginalDefinition))
            return named.MetadataName != generic.MetadataName ? match : null;
        var args = ShapeEmitter.GenericArguments(named);
        var others = ShapeEmitter.GenericArguments(generic);
        for (int i = 0; i < args.Count; i++)
        {
            string? argument = TypeDifference(args[i], others[i], $"{genericType}.GetGenericArguments()[{i}]", ref nextLocal);
            if (argument != null) return $"{match} && {argument}";
        }
        return null;
    }

    private static bool ContainsTypeParameter(ITypeSymbol type) => type switch
    {
        ITypeParameterSymbol => true,
        IArrayTypeSymbol array => ContainsTypeParameter(array.ElementType),
        IPointerTypeSymbol pointer => ContainsTypeParameter(pointer.PointedAtType),
        INamedTypeSymbol named => named.TypeArguments.Any(ContainsTypeParameter) ||
            named.ContainingType != null && ContainsTypeParameter(named.ContainingType),
        _ => false
    };

    // Only count differences that survive CLR signature erasure. Tuple element names, nullable annotations,
    // dynamic vs object, and different spellings of a by-ref parameter do not distinguish overloads.
    private static bool DistinctSignature(IMethodSymbol first, IMethodSymbol second)
    {
        if (first.Parameters.Length != second.Parameters.Length) return true;
        for (int i = 0; i < first.Parameters.Length; i++)
        {
            var a = first.Parameters[i];
            var b = second.Parameters[i];
            if ((a.RefKind == RefKind.None) != (b.RefKind == RefKind.None)) return true;
            if (DistinctType(a.Type, b.Type)) return true;
        }
        return false;
    }

    private static bool DistinctType(ITypeSymbol first, ITypeSymbol second)
    {
        if (first is IArrayTypeSymbol array)
            return second is IArrayTypeSymbol other
                ? array.Rank != other.Rank || DistinctType(array.ElementType, other.ElementType)
                : second is INamedTypeSymbol;
        if (first is not INamedTypeSymbol left) return false;
        if (second is IArrayTypeSymbol) return true;
        if (second is not INamedTypeSymbol right || left.IsTupleType || right.IsTupleType) return false;
        if (left.MetadataName != right.MetadataName) return true;
        if (!SymbolEqualityComparer.Default.Equals(left.OriginalDefinition, right.OriginalDefinition)) return false;
        for (int i = 0; i < left.TypeArguments.Length; i++)
            if (DistinctType(left.TypeArguments[i], right.TypeArguments[i])) return true;
        return false;
    }
}
