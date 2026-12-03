using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class AttributeDataEmitter
{
    internal static StringBuilder Emit(INamedTypeSymbol type, Compilation compilation)
    {
        var items = new StringBuilder();
        foreach (var data in type.GetAttributes())
        {
            if (data.AttributeClass is not { } attribute || data.AttributeConstructor is not { } ctor ||
                !ReflectionSymbols.CanName(attribute, compilation) || !ctor.Parameters.All(p => ReflectionSymbols.CanName(p.Type, compilation)))
                continue;
            var args = data.ConstructorArguments.Select(a => Expression(a, compilation)).ToArray();
            var named = data.NamedArguments.Select(a => (a.Key, Value: Expression(a.Value, compilation))).ToArray();
            if (args.Any(a => a == null) || named.Any(a => a.Value == null))
                continue;
            string parameters = string.Join(", ", ctor.Parameters.Select(p => $"typeof({TypePlanEmitter.Name(p.Type)})"));
            string entries = string.Join(", ", named.Select(a => $"[{SymbolDisplay.FormatLiteral(a.Key, true)}] = {a.Value}"));
            items.AppendLine($"                new(typeof({TypePlanEmitter.Name(attribute)}), new Type[] {{ {parameters} }}, new object?[] {{ {string.Join(", ", args)} }}, new global::System.Collections.Generic.Dictionary<string, object?> {{ {entries} }}),");
        }
        return items;
    }

    private static string? Expression(TypedConstant constant, Compilation compilation)
    {
        if (constant.Kind == TypedConstantKind.Error || constant.Type == null || !ReflectionSymbols.CanName(constant.Type, compilation))
            return null;
        if (constant.IsNull)
            return "null";
        string type = TypePlanEmitter.Name(constant.Type);
        if (constant.Kind == TypedConstantKind.Array)
        {
            var elements = constant.Values.Select(v => Expression(v, compilation)).ToArray();
            return elements.Any(v => v == null) ? null : $"new {type} {{ {string.Join(", ", elements)} }}";
        }
        if (constant.Kind == TypedConstantKind.Type)
            return constant.Value is ITypeSymbol valueType && ReflectionSymbols.CanName(valueType, compilation)
                ? $"typeof({TypePlanEmitter.Name(valueType)})" : null;

        string? literal = constant.Value switch
        {
            string s => SymbolDisplay.FormatLiteral(s, true),
            char c => SymbolDisplay.FormatLiteral(c, true),
            bool b => b ? "true" : "false",
            float f when float.IsNaN(f) => "float.NaN",
            float f when float.IsPositiveInfinity(f) => "float.PositiveInfinity",
            float f when float.IsNegativeInfinity(f) => "float.NegativeInfinity",
            float f => f.ToString("R", CultureInfo.InvariantCulture) + "F",
            double d when double.IsNaN(d) => "double.NaN",
            double d when double.IsPositiveInfinity(d) => "double.PositiveInfinity",
            double d when double.IsNegativeInfinity(d) => "double.NegativeInfinity",
            double d => d.ToString("R", CultureInfo.InvariantCulture) + "D",
            ulong n => n.ToString(CultureInfo.InvariantCulture) + "UL",
            IFormattable n => n.ToString(null, CultureInfo.InvariantCulture),
            _ => null
        };
        return literal == null ? null : $"({type})({literal})";
    }
}
