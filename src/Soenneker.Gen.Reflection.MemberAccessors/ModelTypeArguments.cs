using System.Linq;
using Microsoft.CodeAnalysis;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ModelTypeArguments
{
    internal static ITypeSymbol Apply(ITypeSymbol type, ISymbol construction, Compilation compilation)
    {
        // Actual arguments belong to the caller. Apply this frame only once, even for a recursive M<List<T>> call.
        if (type is ITypeParameterSymbol parameter)
        {
            if (construction is IMethodSymbol method && SymbolEqualityComparer.Default.Equals(parameter.ContainingSymbol, method.OriginalDefinition))
                return method.TypeArguments[parameter.Ordinal];
            for (var owner = construction as INamedTypeSymbol ?? construction.ContainingType; owner != null; owner = owner.ContainingType)
                if (SymbolEqualityComparer.Default.Equals(parameter.ContainingSymbol, owner.OriginalDefinition))
                    return owner.TypeArguments[parameter.Ordinal];
        }
        if (type is IArrayTypeSymbol array)
        {
            var element = Apply(array.ElementType, construction, compilation);
            if (!SymbolEqualityComparer.Default.Equals(element, array.ElementType))
                return compilation.CreateArrayTypeSymbol(element, array.Rank);
        }
        if (type is INamedTypeSymbol { IsGenericType: true, IsUnboundGenericType: false } named)
        {
            var definition = named.ConstructedFrom;
            if (named.ContainingType != null && Apply(named.ContainingType, construction, compilation) is INamedTypeSymbol enclosing &&
                !SymbolEqualityComparer.Default.Equals(enclosing, named.ContainingType))
            {
                var nested = enclosing.GetTypeMembers(named.Name, named.Arity).FirstOrDefault(m =>
                    SymbolEqualityComparer.Default.Equals(m.OriginalDefinition, named.OriginalDefinition));
                if (nested == null) return named;
                definition = nested;
            }
            var arguments = named.TypeArguments.Select(t => Apply(t, construction, compilation)).ToArray();
            if (!SymbolEqualityComparer.Default.Equals(definition, named.ConstructedFrom) || !arguments.SequenceEqual(named.TypeArguments, SymbolEqualityComparer.Default))
                return arguments.Length == 0 ? definition : definition.Construct(arguments);
        }
        return type;
    }
}
