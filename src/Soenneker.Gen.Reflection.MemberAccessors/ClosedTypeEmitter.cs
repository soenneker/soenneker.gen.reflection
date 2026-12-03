using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ClosedTypeEmitter
{
    internal static string Emit(IEnumerable<ITypeSymbol> types)
    {
        var result = new StringBuilder();
        result.AppendLine("        internal static partial Type? GetClosedType(Type definition, params global::System.ReadOnlySpan<Type> arguments) {");
        foreach (var group in types.OfType<INamedTypeSymbol>().Where(t => t.IsGenericType)
                     .GroupBy(t => t.ConstructUnboundGenericType(), SymbolEqualityComparer.Default))
        {
            result.AppendLine($"            if (definition == typeof({TypePlanEmitter.Name(group.First().ConstructUnboundGenericType())})) {{");
            foreach (var type in group)
            {
                var args = new List<ITypeSymbol>();
                for (var parent = type; parent != null; parent = parent.ContainingType)
                    args.InsertRange(0, parent.TypeArguments);
                var conditions = args.Select((arg, i) => $"arguments[{i}] == typeof({TypePlanEmitter.Name(arg)})");
                result.AppendLine($"                if (arguments.Length == {args.Count} && {string.Join(" && ", conditions)}) return typeof({TypePlanEmitter.Name(type)});");
            }
            result.AppendLine("                return null; }");
        }
        result.AppendLine("            return null; }");
        return result.ToString();
    }
}
