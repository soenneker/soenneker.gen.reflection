using System.Linq;
using Microsoft.CodeAnalysis;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ReflectionSymbols
{
    internal static bool IsObsolete(ISymbol symbol)
    {
        foreach (var attribute in symbol.GetAttributes())
            if (attribute.AttributeClass is { Name: "ObsoleteAttribute" } type && type.ToDisplayString() == "System.ObsoleteAttribute")
                return true;
        return false;
    }

    internal static bool CanUnbox(Compilation compilation) =>
        compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.Unsafe")?.GetMembers("Unbox")
            .OfType<IMethodSymbol>().Any(m => m.IsStatic && m.ReturnsByRef && m.Arity == 1) == true;

    internal static bool CanName(ITypeSymbol type, Compilation compilation)
    {
        if (type is IArrayTypeSymbol array)
            return CanName(array.ElementType, compilation);
        if (type is not INamedTypeSymbol named || named.IsFileLocal || named.IsAnonymousType || named.IsUnboundGenericType || named.TypeKind == TypeKind.Error ||
            !compilation.IsSymbolAccessibleWithin(named, compilation.Assembly) ||
            IsObsolete(named))
            return false;
        // An accessible friend type may be file-local in metadata or shadowed by a generated type in the consumer.
        if (named.DeclaredAccessibility == Accessibility.Internal && !SymbolEqualityComparer.Default.Equals(named.ContainingAssembly, compilation.Assembly))
        {
            var definition = named.OriginalDefinition;
            if (!SymbolEqualityComparer.Default.Equals(compilation.GetTypeByMetadataName(SourceMetadataName(definition)), definition))
                return false;
        }
        foreach (var argument in named.TypeArguments)
            if (!CanName(argument, compilation))
                return false;
        return named.ContainingType == null || CanName(named.ContainingType, compilation);
    }

    private static string SourceMetadataName(INamedTypeSymbol type)
    {
        string name = type.Arity == 0 ? type.Name : $"{type.Name}`{type.Arity}";
        if (type.ContainingType != null)
            return SourceMetadataName(type.ContainingType) + "+" + name;
        return type.ContainingNamespace.IsGlobalNamespace ? name : type.ContainingNamespace.ToDisplayString() + "." + name;
    }

}
