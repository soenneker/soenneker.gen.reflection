using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ParameterMetadataEmitter
{
    internal static void AddProviders(List<string> initializers, IMethodSymbol method)
    {
        initializers.Add("HasByRefParameters = " + (method.Parameters.Any(p => p.RefKind != RefKind.None) ? "true" : "false"));
        if (method.Parameters.IsEmpty) return;
        List<string>? flags = null;
        List<string>? defaults = null;
        List<string>? definitions = null;
        foreach (var parameter in method.Parameters)
        {
            if (parameter.RefKind == RefKind.None && parameter.Type is INamedTypeSymbol { IsGenericType: true } named)
                (definitions ??= new List<string>()).Add($"{parameter.Ordinal} => typeof({TypePlanEmitter.Name(named.ConstructUnboundGenericType())}), ");
            var bits = ParameterAttributes.None;
            if (parameter.IsOptional) bits |= ParameterAttributes.Optional;
            if (parameter.RefKind == RefKind.Out) bits |= ParameterAttributes.Out;
            if (parameter.RefKind == RefKind.In) bits |= ParameterAttributes.In;
            bool hasDefault = parameter.HasExplicitDefaultValue;
            object? value = hasDefault ? parameter.ExplicitDefaultValue : null;
            foreach (var data in parameter.GetAttributes())
            {
                switch (data.AttributeClass?.ToDisplayString())
                {
                    case "System.Runtime.InteropServices.DefaultParameterValueAttribute" when !hasDefault && data.ConstructorArguments.Length == 1:
                        value = data.ConstructorArguments[0].Value;
                        hasDefault = true;
                        break;
                    case "System.Runtime.CompilerServices.DateTimeConstantAttribute" when !hasDefault && data.ConstructorArguments.Length == 1 &&
                        data.ConstructorArguments[0].Value is long ticks && ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks:
                        value = new DateTime(ticks);
                        hasDefault = true;
                        break;
                    case "System.Runtime.CompilerServices.DecimalConstantAttribute" when !hasDefault && data.ConstructorArguments.Length == 5 &&
                        data.ConstructorArguments[0].Value is byte scale && scale <= 28 && data.ConstructorArguments[1].Value is byte sign:
                        int Part(int i) => unchecked((int)Convert.ToInt64(data.ConstructorArguments[i].Value, CultureInfo.InvariantCulture));
                        value = new decimal(Part(4), Part(3), Part(2), sign != 0, scale);
                        hasDefault = true;
                        break;
                    case "System.Runtime.InteropServices.InAttribute": bits |= ParameterAttributes.In; break;
                    case "System.Runtime.InteropServices.OutAttribute": bits |= ParameterAttributes.Out; break;
                }
            }
            if (hasDefault)
            {
                bits |= ParameterAttributes.HasDefault;
                if (value != null)
                    (defaults ??= new List<string>()).Add($"{parameter.Ordinal} => {DefaultValue(parameter.Type, value)}, ");
            }
            if (bits != ParameterAttributes.None)
                (flags ??= new List<string>()).Add($"{parameter.Ordinal} => (ParameterAttributes){(int)bits}, ");
        }
        if (flags is not null)
            initializers.Add($"ParameterFlagsProvider = static index => index switch {{ {string.Concat(flags)}_ => ParameterAttributes.None }}");
        if (definitions is not null)
            initializers.Add($"ParameterGenericDefinitionProvider = static index => index switch {{ {string.Concat(definitions)}_ => null }}");
        else if (method.MethodKind == MethodKind.Constructor && !method.Parameters.IsEmpty)
            initializers.Add("ParameterGenericDefinitionProvider = static _ => null");
        if (defaults is not null)
            initializers.Add($"ParameterDefaultProvider = static index => index switch {{ {string.Concat(defaults)}_ => null }}");
    }

    private static string DefaultValue(ITypeSymbol type, object value)
    {
        string? literal = value switch
        {
            DateTime date => $"new global::System.DateTime({date.Ticks}L)",
            decimal number => number.ToString(CultureInfo.InvariantCulture) + "M",
            float number when float.IsNaN(number) => "float.NaN",
            float number when float.IsPositiveInfinity(number) => "float.PositiveInfinity",
            float number when float.IsNegativeInfinity(number) => "float.NegativeInfinity",
            float number => number.ToString("R", CultureInfo.InvariantCulture) + "F",
            double number when double.IsNaN(number) => "double.NaN",
            double number when double.IsPositiveInfinity(number) => "double.PositiveInfinity",
            double number when double.IsNegativeInfinity(number) => "double.NegativeInfinity",
            double number => number.ToString("R", CultureInfo.InvariantCulture) + "D",
            byte number => $"(byte){number}", sbyte number => $"(sbyte){number}",
            ushort number => $"(ushort){number}", short number => $"(short){number}",
            uint number => number.ToString(CultureInfo.InvariantCulture) + "U",
            long number => number.ToString(CultureInfo.InvariantCulture) + "L",
            ulong number => number.ToString(CultureInfo.InvariantCulture) + "UL",
            _ => SymbolDisplay.FormatPrimitive(value, true, false)
        };
        if (literal == null)
            return "throw new global::System.NotSupportedException(\"Parameter default could not be represented.\")";
        return type.TypeKind == TypeKind.Enum ? $"({TypePlanEmitter.Name(type)})({literal})" : literal;
    }
}
