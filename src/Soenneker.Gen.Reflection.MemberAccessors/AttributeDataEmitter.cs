using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal sealed class AttributeDataEmitter
{
    private readonly Dictionary<string, int> _tables = new(StringComparer.Ordinal);
    private readonly StringBuilder _output;

    internal AttributeDataEmitter(StringBuilder output) => _output = output;

    internal string? Table(ImmutableArray<AttributeData> attributes, Compilation compilation) =>
        attributes.IsDefaultOrEmpty ? null : Table((IEnumerable<AttributeData>)attributes, compilation);

    internal string? Table(IEnumerable<AttributeData> attributes, Compilation compilation)
    {
        string items = Emit(attributes, compilation).ToString();
        if (items.Length == 0)
            return null;
        if (!_tables.TryGetValue(items, out int index))
        {
            index = _tables.Count;
            _tables.Add(items, index);
            _output.AppendLine($"        private static class AttributeTable{index} {{");
            _output.AppendLine($"            internal static readonly global::System.Collections.Generic.IReadOnlyList<GeneratedAttributeData> Data = global::System.Array.AsReadOnly(new GeneratedAttributeData[] {{ {items} }});");
            _output.AppendLine($"            static AttributeTable{index}() {{ }}");
            _output.AppendLine("        }");
        }
        return $"AttributeTable{index}.Data";
    }
    internal string? InheritedTable(ISymbol symbol, Compilation compilation, string? declared)
    {
        if (AttributeInheritance.Parent(symbol) == null)
            return null;
        var inherited = Table(AttributeInheritance.Collect(symbol), compilation);
        return inherited == declared ? null : inherited;
    }

    private static StringBuilder Emit(IEnumerable<AttributeData> attributes, Compilation compilation)
    {
        var items = new StringBuilder();
        foreach (var data in attributes)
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
            string factory = "null";
            bool accessible = args.Length == ctor.Parameters.Length && compilation.IsSymbolAccessibleWithin(ctor, compilation.Assembly) && !ReflectionSymbols.IsObsolete(ctor);
            var assignments = new List<string>();
            for (var t = attribute; accessible && t != null; t = t.BaseType)
                if (t.GetMembers().Any(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true }))
                    accessible = false;

            foreach (var entry in named)
            {
                ISymbol? symbol = null;
                for (var t = attribute; t != null && symbol == null; t = t.BaseType)
                    symbol = t.GetMembers(entry.Key).FirstOrDefault();
                if (symbol == null || ReflectionSymbols.IsObsolete(symbol) || symbol is IPropertySymbol property &&
                    (property.SetMethod == null || ReflectionSymbols.IsObsolete(property.SetMethod) || !compilation.IsSymbolAccessibleWithin(property.SetMethod, compilation.Assembly)))
                    accessible = false;
                assignments.Add($"@{entry.Key} = {entry.Value}!");
            }
            if (accessible)
            {
                string arguments = string.Join(", ", ctor.Parameters.Select((p, i) => $"({TypePlanEmitter.Name(p.Type)})({args[i]})!"));
                factory = $"static () => new {TypePlanEmitter.Name(attribute)}({arguments})";
                if (assignments.Count != 0)
                    factory += $" {{ {string.Join(", ", assignments)} }}";
            }
            string parameterTypes = parameters.Length == 0 ? "Type.EmptyTypes" : $"new Type[] {{ {parameters} }}";
            string argumentsArray = args.Length == 0 ? "Array.Empty<object?>()" : $"new object?[] {{ {string.Join(", ", args)} }}";
            string namedArguments = named.Length == 0 ? "null" : $"new global::System.Collections.Generic.Dictionary<string, object?> {{ {entries} }}";
            items.AppendLine($"                new(typeof({TypePlanEmitter.Name(attribute)}), {parameterTypes}, {argumentsArray}, {namedArguments}, {factory}),");
        }
        return items;
    }

    internal string Initializer(ISymbol symbol, Compilation compilation, string? extra = null)
    {
        var parts = new List<string> { $"DeclaringType = typeof({TypePlanEmitter.Name(symbol.ContainingType!)})" };
        if (extra != null)
            parts.Add(extra);
        if (symbol is IFieldSymbol field)
        {
            // Decimal constants are stored in static readonly fields with a DecimalConstantAttribute.
            bool decimalConstant = field.IsConst && field.Type.SpecialType == SpecialType.System_Decimal;
            if (field.IsConst && !decimalConstant)
                parts.Add("IsLiteral = true");
            if (field.IsReadOnly || decimalConstant)
                parts.Add("IsInitOnly = true");
        }
        var declared = Table(symbol.GetAttributes(), compilation);
        if (declared != null)
            parts.Add("AttributeProvider = static () => " + declared);
        if (InheritedTable(symbol, compilation, declared) is { } inherited)
            parts.Add("InheritedAttributeProvider = static () => " + inherited);
        if (symbol is IMethodSymbol method)
        {
            ParameterMetadataEmitter.AddProviders(parts, method);
            if (Table(method.GetReturnTypeAttributes(), compilation) is { } result)
                parts.Add("ReturnAttributeProvider = static () => " + result);
            StringBuilder? cases = null;
            for (int i = 0; i < method.Parameters.Length; i++)
            {
                if (Table(method.Parameters[i].GetAttributes(), compilation) is { } table)
                    (cases ??= new StringBuilder()).Append(i).Append(" => ").Append(table).Append(", ");
            }
            if (cases is not null)
                parts.Add($"ParameterAttributeProvider = static index => index switch {{ {cases}_ => global::System.Array.Empty<GeneratedAttributeData>() }}");
        }
        return $" {{ {string.Join(", ", parts)} }}";
    }
    internal static string? Expression(TypedConstant constant, Compilation compilation)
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
