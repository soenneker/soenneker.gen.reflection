using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class GenericConstraints
{
    internal static bool Accepts(ITypeParameterSymbol parameter, ITypeSymbol argument, Compilation compilation)
    {
        if (argument.TypeKind == TypeKind.Interface && argument.AllInterfaces.Concat(new[] { (INamedTypeSymbol)argument })
            .Any(i => i.GetMembers().Any(m => m.IsStatic && m.IsAbstract)))
            return false;

        bool nullable = argument.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        if (parameter.HasReferenceTypeConstraint && !argument.IsReferenceType ||
            parameter.HasValueTypeConstraint && (!argument.IsValueType || nullable) ||
            parameter.HasUnmanagedTypeConstraint && (!argument.IsUnmanagedType || nullable) ||
            nullable && (parameter.HasNotNullConstraint || !parameter.ConstraintTypes.IsEmpty))
            return false;

        if (parameter.HasConstructorConstraint && !argument.IsValueType &&
            (argument is not INamedTypeSymbol named || named.IsAbstract ||
             !named.InstanceConstructors.Any(c => c.DeclaredAccessibility == Accessibility.Public && c.Parameters.IsEmpty &&
                 !ReflectionSymbols.IsObsolete(c))))
            return false;

        // Required-member constructors and dependent constraints need the compiler's full constraint binder.
        // A closed type already used in ordinary C# is collected independently.
        if (parameter.HasConstructorConstraint && argument is INamedTypeSymbol constructed)
            for (var t = constructed; t != null; t = t.BaseType)
                if (t.GetMembers().Any(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true }))
                    return false;
        foreach (var constraint in parameter.ConstraintTypes)
        {
            if (!ReflectionSymbols.CanName(constraint, compilation))
                return false;
            var conversion = ((CSharpCompilation)compilation).ClassifyConversion(argument, constraint);
            if (!conversion.IsIdentity && !conversion.IsBoxing && !(conversion.IsReference && conversion.IsImplicit))
                return false;
        }
        return true;
    }
}
