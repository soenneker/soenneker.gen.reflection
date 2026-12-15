using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class AttributeInheritance
{
    internal static IEnumerable<AttributeData> Collect(ISymbol declaration)
    {
        var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        for (ISymbol? current = declaration; current != null; current = Parent(current))
        {
            foreach (var data in current.GetAttributes())
            {
                if (data.AttributeClass is not { } type)
                    continue;
                if (!Microsoft.CodeAnalysis.SymbolEqualityComparer.Default.Equals(current, declaration))
                {
                    var usage = GetUsage(type);
                    if (!usage.Inherited || (!usage.Multiple && seen.Contains(type)))
                        continue;
                }
                seen.Add(type);
                yield return data;
            }
        }
    }

    internal static ISymbol? Parent(ISymbol symbol) => symbol switch
    {
        INamedTypeSymbol type => type.BaseType,
        IMethodSymbol method => method.OverriddenMethod,
        IPropertySymbol property => property.OverriddenProperty,
        IEventSymbol ev => ev.OverriddenEvent,
        _ => null
    };

    internal static (bool Inherited, bool Multiple) GetUsage(INamedTypeSymbol type)
    {
        for (var current = type; current != null; current = current.BaseType)
        {
            var usage = current.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "System.AttributeUsageAttribute");
            if (usage == null)
                continue;
            bool inherited = true, multiple = false;
            foreach (var arg in usage.NamedArguments)
                if (arg.Key == "Inherited") inherited = arg.Value.Value is true;
                else if (arg.Key == "AllowMultiple") multiple = arg.Value.Value is true;
            return (inherited, multiple);
        }
        return (true, false);
    }
}
