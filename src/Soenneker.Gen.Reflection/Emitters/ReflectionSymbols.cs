using System.Linq;
using Microsoft.CodeAnalysis;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ReflectionSymbols
{
    internal static bool IsObsolete(ISymbol symbol) =>
        symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.ObsoleteAttribute");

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
        return named.TypeArguments.All(arg => CanName(arg, compilation)) &&
               (named.ContainingType == null || CanName(named.ContainingType, compilation));
    }

}
