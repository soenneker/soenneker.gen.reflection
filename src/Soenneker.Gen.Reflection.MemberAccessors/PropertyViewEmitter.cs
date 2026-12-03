using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class PropertyViewEmitter
{
    internal static string Emit(List<(ITypeSymbol Type, int Index)> entries, Dictionary<ISymbol, string> accessors, Compilation compilation)
    {
        var output = new StringBuilder();
        foreach (var entry in entries)
        {
            if (entry.Type is not INamedTypeSymbol type || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                continue;
            var members = new List<(BindingFlags Required, bool Inherited, string? Access, string? Name, string? ValueType)>();
            var seen = new Dictionary<string, List<IPropertySymbol>>(System.StringComparer.Ordinal);
            bool incompleteDerivedMetadata = false;
            for (var owner = type; owner != null && owner.SpecialType != SpecialType.System_Object; owner = owner.BaseType)
            {
                bool inherited = !SymbolEqualityComparer.Default.Equals(owner, type);
                bool reference = !owner.Locations.Any(location => location.IsInSource);
                bool partial = owner.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax syntax &&
                    syntax.Modifiers.Any(SyntaxKind.PartialKeyword));
                if (partial || reference)
                    foreach (var scope in new[] { BindingFlags.Instance, BindingFlags.Static })
                    {
                        Add(BindingFlags.NonPublic, scope, null);
                        if (partial)
                            Add(BindingFlags.Public, scope, null);
                    }

                foreach (var property in owner.GetMembers().OfType<IPropertySymbol>())
                {
                    if (inherited && property.DeclaredAccessibility == Accessibility.Private)
                        continue;
                    if (!seen.TryGetValue(property.MetadataName, out var overloads))
                        seen.Add(property.MetadataName, overloads = new List<IPropertySymbol>());
                    var hiddenBy = overloads.FirstOrDefault(p => SameSignature(p, property));
                    if (hiddenBy != null && !SymbolEqualityComparer.Default.Equals(hiddenBy.ContainingType, owner))
                        continue;
                    overloads.Add(property);

                    string? descriptor = null;
                    if (hiddenBy == null && !incompleteDerivedMetadata && accessors.TryGetValue(property, out var accessor))
                        descriptor = $"new GeneratedProperty({accessor})";
                    Add(property.DeclaredAccessibility == Accessibility.Public ? BindingFlags.Public : BindingFlags.NonPublic,
                        property.IsStatic ? BindingFlags.Static : BindingFlags.Instance, descriptor, property.MetadataName,
                        !incompleteDerivedMetadata && hiddenBy == null && property.RefKind == RefKind.None && ReflectionSymbols.CanName(property.Type, compilation) ? TypePlanEmitter.Name(property.Type) : null);
                }
                // Unimported declarations can hide properties on more distant bases.
                incompleteDerivedMetadata |= partial || reference;

                void Add(BindingFlags visibility, BindingFlags scope, string? descriptor, string? name = null, string? valueType = null)
                {
                    var required = scope | visibility;
                    if (inherited && scope == BindingFlags.Static)
                        required |= BindingFlags.FlattenHierarchy;
                    members.Add((required, inherited, descriptor, name, valueType));
                }
            }
            BindingViewEmitter.EmitNamed(output, entry.Index, "Property", members);
            BindingViewEmitter.Emit(output, $"PropertyViews{entry.Index}", "GeneratedProperty", members);
        }
        return output.ToString();
    }

    private static bool SameSignature(IPropertySymbol first, IPropertySymbol second)
    {
        if (SymbolEqualityComparer.Default.Equals(first.Type, second.Type))
            for (var overridden = first.OverriddenProperty; overridden != null; overridden = overridden.OverriddenProperty)
                if (SymbolEqualityComparer.Default.Equals(overridden, second))
                    return true;
        // CLR signature hiding compares metadata signatures before substituting the closed type arguments.
        first = first.OriginalDefinition;
        second = second.OriginalDefinition;
        if (first.IsStatic != second.IsStatic || first.RefKind != second.RefKind ||
            !SameType(first.Type, second.Type) || first.Parameters.Length != second.Parameters.Length ||
            !first.TypeCustomModifiers.SequenceEqual(second.TypeCustomModifiers) || !first.RefCustomModifiers.SequenceEqual(second.RefCustomModifiers))
            return false;
        for (int i = 0; i < first.Parameters.Length; i++)
        {
            var a = first.Parameters[i];
            var b = second.Parameters[i];
            if ((a.RefKind == RefKind.None) != (b.RefKind == RefKind.None) || !SameType(a.Type, b.Type) ||
                !a.CustomModifiers.SequenceEqual(b.CustomModifiers) || !a.RefCustomModifiers.SequenceEqual(b.RefCustomModifiers))
                return false;
        }
        return true;
    }

    private static bool SameType(ITypeSymbol a, ITypeSymbol b)
    {
        if (SymbolEqualityComparer.Default.Equals(a, b))
            return true;
        if (a is ITypeParameterSymbol x && b is ITypeParameterSymbol y)
            return MetadataOrdinal(x) == MetadataOrdinal(y);
        if (a is IArrayTypeSymbol array && b is IArrayTypeSymbol other)
            return array.Rank == other.Rank && array.IsSZArray == other.IsSZArray && SameType(array.ElementType, other.ElementType);
        if (a is not INamedTypeSymbol first || b is not INamedTypeSymbol second ||
            !SymbolEqualityComparer.Default.Equals(first.OriginalDefinition, second.OriginalDefinition))
            return false;
        if (first.ContainingType != null && !SameType(first.ContainingType, second.ContainingType!))
            return false;
        for (int i = 0; i < first.TypeArguments.Length; i++)
            if (!SameType(first.TypeArguments[i], second.TypeArguments[i]))
                return false;
        return true;
    }

    private static int MetadataOrdinal(ITypeParameterSymbol parameter)
    {
        int ordinal = parameter.Ordinal;
        for (var enclosing = parameter.ContainingType?.ContainingType; enclosing != null; enclosing = enclosing.ContainingType)
            ordinal += enclosing.Arity;
        return ordinal;
    }
}
