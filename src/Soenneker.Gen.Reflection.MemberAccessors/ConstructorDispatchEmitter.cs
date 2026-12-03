using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ConstructorDispatchEmitter
{
    internal static string? Body(INamedTypeSymbol type, Compilation compilation)
    {
        if (!ReflectionSymbols.CanName(type, compilation) || type.TypeKind is not (TypeKind.Class or TypeKind.Struct) ||
            type.IsAbstract || type.IsComImport || type.IsRefLikeType ||
            type.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword)))
            return null;

        var constructors = type.InstanceConstructors.Where(c => c.DeclaredAccessibility == Accessibility.Public).ToArray();
        if (type.InstanceConstructors.Any(c => c.GetAttributes().Any(a =>
                a.AttributeClass?.ToDisplayString() == "System.Runtime.CompilerServices.OverloadResolutionPriorityAttribute")))
            return null;
        if (constructors.Any(c => c.IsVararg || c.Parameters.Any(p => p.RefKind != RefKind.None || p.IsParams || p.IsOptional)))
            return null;
        bool required = false;
        for (var t = type; t != null; t = t.BaseType)
            required |= t.GetMembers().Any(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true });

        var code = new StringBuilder();
        int index = 0;
        foreach (var group in constructors.Where(c => !c.Parameters.IsEmpty).GroupBy(c => c.Parameters.Length))
        {
            bool uniqueArity = group.Count() == 1;
            foreach (var ctor in group)
            {
                if (ctor.HasUnsupportedMetadata || ReflectionSymbols.IsObsolete(ctor) ||
                    required && !ctor.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute") ||
                    ctor.Parameters.Any(p => !ReflectionSymbols.CanName(p.Type, compilation) || p.Type.IsRefLikeType ||
                        p.Type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T))
                    continue;

                var checks = new List<string> { $"arguments.Length == {group.Key}" };
                var values = new List<string>();
                foreach (var p in ctor.Parameters)
                {
                    string name = TypePlanEmitter.Name(p.Type);
                    string value = $"arg{index}_{p.Ordinal}";
                    checks.Add($"arguments[{p.Ordinal}] is {name} {value}");
                    // Activator processes Missing.Value as a request for the parameter default.
                    if (p.Type.IsReferenceType && (!p.Type.IsSealed || name == "global::System.Reflection.Missing"))
                        checks.Add($"!object.ReferenceEquals({value}, global::System.Type.Missing)");
                    // A second same-arity overload may be a better match for a derived value.
                    if (!uniqueArity && !p.Type.IsValueType)
                        checks.Add($"((object){value}).GetType() == typeof({name})");
                    values.Add(value);
                }
                code.AppendLine($"            if ({string.Join(" && ", checks)}) {{ instance = new {TypePlanEmitter.Name(type)}({string.Join(", ", values)}); return true; }}");
                index++;
            }
        }
        if (code.Length == 0) return null;
        code.AppendLine("            instance = null; return false;");
        return code.ToString();
    }
}
