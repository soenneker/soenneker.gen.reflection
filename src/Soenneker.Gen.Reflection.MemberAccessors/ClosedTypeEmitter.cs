using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ClosedTypeEmitter
{
    internal static string Emit(IEnumerable<ITypeSymbol> types)
    {
        var result = new StringBuilder();
        result.AppendLine("        internal static partial Type? GetClosedType(Type definition, params global::System.ReadOnlySpan<Type> arguments) {");
        result.AppendLine("            Type? match = MatchRegistered(definition, arguments);");
        result.AppendLine("            if (match == null) FindObserved(definition, arguments, ref match);");
        result.AppendLine("            return match; }");
        result.AppendLine("        static partial void FindObserved(Type definition, global::System.ReadOnlySpan<Type> arguments, ref Type? result);");
        result.AppendLine("        private static Type? MatchRegistered(Type definition, global::System.ReadOnlySpan<Type> arguments) {");
        AppendMatches(result, types);
        result.AppendLine("            return null; }");
        return result.ToString();
    }

    internal static void AppendMatches(StringBuilder result, IEnumerable<ITypeSymbol> types)
    {
        var groups = types.OfType<INamedTypeSymbol>().Where(t => t.IsGenericType)
            .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
            .GroupBy(t => t.ConstructUnboundGenericType(), SymbolEqualityComparer.Default).ToArray();
        bool byName = groups.Length > 8;
        if (byName)
            result.AppendLine("            if (definition?.GetType() == typeof(object).GetType()) switch (definition.Name) {");
        foreach (var names in groups.GroupBy(g => g.First().MetadataName))
        {
            if (byName)
                result.AppendLine($"            case {SymbolDisplay.FormatLiteral(names.Key, true)}:");
            foreach (var group in names)
            {
                result.AppendLine($"            if (object.ReferenceEquals(definition, typeof({TypePlanEmitter.Name(group.First().ConstructUnboundGenericType())}))) {{");
                foreach (var type in group)
                {
                    var args = new List<ITypeSymbol>();
                    for (var parent = type; parent != null; parent = parent.ContainingType)
                        args.InsertRange(0, parent.TypeArguments);
                    var conditions = args.Select((arg, i) => $"object.ReferenceEquals(arguments[{i}], typeof({TypePlanEmitter.Name(arg)}))");
                    result.AppendLine($"                if (arguments.Length == {args.Count} && {string.Join(" && ", conditions)}) return typeof({TypePlanEmitter.Name(type)});");
                }
                result.AppendLine("                return null; }");
            }
            if (byName)
                result.AppendLine("                break;");
        }
        if (byName)
            result.AppendLine("            }");
    }
}
