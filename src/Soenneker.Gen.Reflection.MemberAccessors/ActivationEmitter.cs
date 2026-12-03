using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ActivationEmitter
{
    internal static string? Creation(INamedTypeSymbol type, Compilation compilation)
    {
        if (!ReflectionSymbols.CanName(type, compilation) || type.IsAbstract || type.IsStatic || type.IsComImport ||
            type.IsRefLikeType || type.SpecialType == SpecialType.System_Void || type.TypeKind is not (TypeKind.Class or TypeKind.Struct or TypeKind.Enum) ||
            type.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax d && d.Modifiers.Any(SyntaxKind.PartialKeyword)))
            return null;

        string name = TypePlanEmitter.AnnotatedName(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
        if (type.TypeKind == TypeKind.Enum || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            return $"default({name})";
        var constructor = type.InstanceConstructors.FirstOrDefault(c => c.Parameters.IsEmpty);
        if (type.IsValueType && (constructor == null || constructor.IsImplicitlyDeclared))
            return $"default({name})";
        if (constructor == null || constructor.DeclaredAccessibility != Accessibility.Public ||
            constructor.HasUnsupportedMetadata || ReflectionSymbols.IsObsolete(constructor))
            return null;

        if (!constructor.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute"))
            for (var parent = type; parent != null; parent = parent.BaseType)
                if (parent.GetMembers().Any(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true }))
                    return null;

        return $"new {name}()";
    }

    internal static string ArrayCreation(ITypeSymbol element, string lengths)
    {
        var dimensions = new StringBuilder();
        while (element is IArrayTypeSymbol nested)
        {
            dimensions.Append('[').Append(',', nested.Rank - 1).Append(']');
            element = nested.ElementType;
        }
        return $"new {TypePlanEmitter.Name(element)}[{lengths}]{dimensions}";
    }
}
