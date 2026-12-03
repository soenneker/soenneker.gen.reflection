using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class FieldViewEmitter
{
    internal static string Emit(List<(ITypeSymbol Type, int Index)> entries, Dictionary<ISymbol, string> accessors, Compilation compilation)
    {
        var output = new StringBuilder();
        foreach (var entry in entries)
        {
            if (entry.Type is not INamedTypeSymbol type || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                continue;
            var fields = new List<(BindingFlags Required, bool Inherited, string? Access, string? Name, string? ValueType)>();
            for (var owner = type; owner != null; owner = owner.BaseType)
            {
                bool inherited = !SymbolEqualityComparer.Default.Equals(owner, type);
                if (owner.SpecialType == SpecialType.System_Object)
                    break;
                var declarations = owner.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).OfType<TypeDeclarationSyntax>().ToArray();
                if (declarations.Any(d => d.Modifiers.Any(SyntaxKind.PartialKeyword)))
                    foreach (var visibility in new[] { BindingFlags.Public, BindingFlags.NonPublic })
                        foreach (var scope in new[] { BindingFlags.Static, BindingFlags.Instance })
                            Add(visibility, scope, null);
                if (!owner.Locations.Any(l => l.IsInSource))
                {
                    Add(BindingFlags.NonPublic, BindingFlags.Instance, null);
                    Add(BindingFlags.NonPublic, BindingFlags.Static, null);
                }
                // Some backing storage is synthesized after source generation.
                if (!inherited && (declarations.Any(d => d.ParameterList != null) || owner.TypeKind == TypeKind.Delegate))
                    Add(BindingFlags.NonPublic, BindingFlags.Instance, null);
                if (!inherited)
                    foreach (var ev in owner.GetMembers().OfType<IEventSymbol>())
                        if (ev.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is VariableDeclaratorSyntax))
                            Add(BindingFlags.NonPublic, ev.IsStatic ? BindingFlags.Static : BindingFlags.Instance, null);
                if (owner.TypeKind == TypeKind.Enum)
                    Add(BindingFlags.Public, BindingFlags.Instance, null);

                foreach (var field in owner.GetMembers().OfType<IFieldSymbol>()
                             .OrderBy(StorageOrder))
                {
                    if (inherited && field.DeclaredAccessibility == Accessibility.Private)
                        continue;
                    accessors.TryGetValue(field, out string? accessor);
                    Add(field.DeclaredAccessibility == Accessibility.Public ? BindingFlags.Public : BindingFlags.NonPublic,
                        field.IsStatic ? BindingFlags.Static : BindingFlags.Instance, accessor, field.MetadataName,
                        field.RefKind == RefKind.None && ReflectionSymbols.CanName(field.Type, compilation) ? TypePlanEmitter.Name(field.Type) : null);
                }

                void Add(BindingFlags visibility, BindingFlags scope, string? accessor, string? name = null, string? valueType = null)
                {
                    var required = scope | visibility;
                    if (inherited && scope == BindingFlags.Static)
                        required |= BindingFlags.FlattenHierarchy;
                    fields.Add((required, inherited, accessor, name, valueType));
                }
            }

            BindingViewEmitter.EmitNamed(output, entry.Index, "Field", fields);
            BindingViewEmitter.Emit(output, $"FieldViews{entry.Index}", "GeneratedDataMember", fields);
        }
        return output.ToString();
    }

    private static int StorageOrder(IFieldSymbol field)
    {
        if (!field.IsStatic)
            return 0;
        if (field.IsConst && field.Type.SpecialType != SpecialType.System_Decimal)
            return 3;
        return field.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.ThreadStaticAttribute") ? 2 : 1;
    }
}
