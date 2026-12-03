using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class CatalogEmitter
{
    internal static string Emit(IEnumerable<INamedTypeSymbol> requested, CSharpCompilation compilation, System.Action<ITypeSymbol> visit)
    {
        var contracts = requested.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).Where(t => CanUse(t, compilation)).ToArray();
        var body = new StringBuilder();
        var tables = new StringBuilder();
        if (contracts.Length != 0)
        {
            var candidates = SourceTypes(compilation.Assembly.GlobalNamespace)
                .Where(t => t.TypeKind is TypeKind.Class or TypeKind.Struct && !t.IsAbstract && !t.IsStatic && !t.IsRefLikeType && CanUse(t, compilation))
                .OrderBy(t => t.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), System.StringComparer.Ordinal).ToArray();
            for (int i = 0; i < contracts.Length; i++)
            {
                var contract = contracts[i];
                var matches = candidates.Where(t => Matches(t, contract, compilation)).ToArray();
                foreach (var match in matches)
                    if (!match.IsGenericType)
                        visit(match);
                string entries = string.Join(", ", matches.Select(t => $"typeof({TypePlanEmitter.Name(t.IsGenericType ? t.ConstructUnboundGenericType() : t)})"));
                tables.AppendLine($"        private static class Catalog{i} {{");
                tables.AppendLine($"            internal static readonly global::System.Collections.Generic.IReadOnlyList<Type> Types = Array.AsReadOnly(new Type[] {{ {entries} }});");
                tables.AppendLine($"            static Catalog{i}() {{ }}");
                tables.AppendLine("        }");
                body.AppendLine($"            if (contract == typeof({TypePlanEmitter.Name(contract)})) return Catalog{i}.Types;");
            }
        }
        tables.AppendLine("        internal static partial global::System.Collections.Generic.IReadOnlyList<Type> GetImplementations(Type contract) {");
        tables.Append(body);
        tables.AppendLine("            return Array.Empty<Type>(); }");
        return tables.ToString();
    }

    private static bool Matches(INamedTypeSymbol candidate, INamedTypeSymbol contract, CSharpCompilation compilation)
    {
        if (!contract.IsUnboundGenericType)
        {
            if (candidate.IsGenericType)
                return false;
            var conversion = compilation.ClassifyConversion(candidate, contract);
            return conversion.IsImplicit && (conversion.IsReference || conversion.IsBoxing || conversion.IsIdentity);
        }

        for (var current = candidate; current != null; current = current.BaseType)
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, contract.OriginalDefinition))
                return true;
        return candidate.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, contract.OriginalDefinition));
    }

    private static bool CanUse(INamedTypeSymbol type, Compilation compilation)
    {
        for (var current = type; current != null; current = current.ContainingType)
            if (current.IsFileLocal || current.IsAnonymousType || ReflectionSymbols.IsObsolete(current) ||
                !compilation.IsSymbolAccessibleWithin(current.OriginalDefinition, compilation.Assembly))
                return false;
        return type.IsUnboundGenericType || type.IsDefinition || ReflectionSymbols.CanName(type, compilation);
    }

    private static IEnumerable<INamedTypeSymbol> SourceTypes(INamespaceOrTypeSymbol parent)
    {
        foreach (var member in parent.GetMembers())
        {
            if (member is INamedTypeSymbol type)
            {
                if (type.IsImplicitlyDeclared || !type.Locations.Any(l => l.IsInSource))
                    continue;
                yield return type;
            }
            if (member is INamespaceOrTypeSymbol child)
                foreach (var nested in SourceTypes(child))
                    yield return nested;
        }
    }
}
