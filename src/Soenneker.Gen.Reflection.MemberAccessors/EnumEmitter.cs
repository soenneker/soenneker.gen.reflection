using System;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class EnumEmitter
{
    internal static void Emit(StringBuilder output, INamedTypeSymbol type)
    {
        string owner = TypePlanEmitter.Name(type);
        var fields = Constants(type);
        string Value(ulong bits) => $"unchecked(({owner}){bits}UL)";
        string names = string.Join(", ", fields.Select(f => f.Name));
        string values = string.Join(", ", fields.Select(f => Value(f.Bits)));
        var indexed = fields.Select((f, i) => (f.Name, f.Bits, Index: i)).ToArray();
        string byName = string.Concat(indexed.Select(f => $"{f.Name} => {f.Index}, "));
        string byValue = string.Concat(indexed.GroupBy(f => f.Bits).Select(g => $"{Value(g.Key)} => {g.First().Index}, "));
        string flags = type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.FlagsAttribute") ? "true" : "false";
        TypePlanEmitter.Holder(output, "IGeneratedEnum", "EnumInfo",
            $"new GeneratedEnumInfo<{owner}>(typeof({TypePlanEmitter.Name(type.EnumUnderlyingType!)}), {flags}, " +
            $"new string[] {{ {names} }}, new {owner}[] {{ {values} }}, " +
            $"static name => name switch {{ {byName}_ => -1 }}, static value => value switch {{ {byValue}_ => -1 }})");
    }

    internal static (string Name, ulong Bits)[] Constants(INamedTypeSymbol type) =>
        type.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue)
            .Select(f => (Name: SymbolDisplay.FormatLiteral(f.Name, true), Bits: Bits(f.ConstantValue!)))
            .OrderBy(f => f.Bits).ToArray();

    internal static ulong Bits(object value) => value is ulong n ? n : unchecked((ulong)Convert.ToInt64(value));
}
