using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class PropertyValueQueryEmitter
{
    internal static string? Body(IInvocationOperation call, Compilation compilation, CancellationToken ct)
    {
        bool write = call.TargetMethod.Name == "SetValue";
        int required = write ? 2 : 1;
        bool indexed = call.Arguments.Length == required + 1;
        if ((!indexed && call.Arguments.Length != required) ||
            MemberLookupOrigin.Find(call.Instance, compilation, ct) is not { TargetMethod.Name: "GetProperty", Instance: not null } lookup)
            return null;

        var framework = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        if (!SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Reflection.PropertyInfo")) ||
            !SymbolEqualityComparer.Default.Equals(lookup.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Type"))) return null;

        string? branches = MemberLookupOrigin.DescriptorBranches(lookup, compilation, ct, "property",
            (type, guard) => Branch(lookup, type, compilation, ct, guard, write, indexed));
        if (branches == null) return null;
        string parameters = "this global::System.Reflection.PropertyInfo property, object? target" +
            (write ? ", object? value" : "") + (indexed ? ", object?[]? index" : "");
        string arguments = "target" + (write ? ", value" : "") + (indexed ? ", index" : "");
        return $"{(write ? "void" : "object?")} $method({parameters}) {{\n" + branches +
            $"\n            {(write ? "" : "return ")}property!.{call.TargetMethod.Name}({arguments}); }}";
    }

    private static string? Branch(IInvocationOperation lookup, INamedTypeSymbol type, Compilation compilation, CancellationToken ct,
        string guard, bool write, bool indexed)
    {
        if (MemberLookupQueryEmitter.FindProperty(lookup, type, compilation, ct, allowReferenced: true) is not { RefKind: RefKind.None } property ||
            (!property.IsIndexer && !property.CanBeReferencedByName) || property.HasUnsupportedMetadata || property.Type.IsRefLikeType || !ReflectionSymbols.CanName(property.Type, compilation) ||
            !ReflectionSymbols.CanName(property.ContainingType, compilation) || ReflectionSymbols.IsObsolete(property)) return null;
        var accessor = write ? property.SetMethod : property.GetMethod;
        if (accessor is not { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false } || accessor.HasUnsupportedMetadata ||
            accessor.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() != "System.Runtime.CompilerServices.CompilerGeneratedAttribute")) return null;

        string owner = TypePlanEmitter.Name(property.ContainingType);
        if (!SymbolEqualityComparer.Default.Equals(property.ContainingAssembly, compilation.Assembly))
        {
            if (!property.IsIndexer && property.ContainingType.GetMembers(property.Name).Length != 1) return null;
            guard += $" && object.ReferenceEquals(property!.DeclaringType, typeof({owner}))";
        }
        bool boxed = !property.IsStatic && property.ContainingType.IsValueType;
        if (boxed && (property.ContainingType.IsRefLikeType || !ReflectionSymbols.CanUnbox(compilation))) return null;
        string receiver = property.IsStatic ? owner : boxed ? $"global::System.Runtime.CompilerServices.Unsafe.Unbox<{owner}>(target!)" : "instance";
        string access = receiver + ".@" + property.Name;
        string indexGuard = indexed ? " && (index == null || index.Length == 0)" : "";
        if (property.IsIndexer)
        {
            if (!indexed || property.ExplicitInterfaceImplementations.Length != 0 ||
                !CanBindIndexer(property) ||
                property.Parameters.Any(p => p.RefKind != RefKind.None || p.Type.TypeKind == TypeKind.Dynamic || p.Type.IsRefLikeType || !ReflectionSymbols.CanName(p.Type, compilation))) return null;
            indexGuard = $" && index is {{ Length: {property.Parameters.Length} }}";
            foreach (var parameter in property.Parameters)
            {
                string item = "key" + parameter.Ordinal;
                indexGuard += $" && index[{parameter.Ordinal}] is {PatternType(parameter.Type)} {item}";
                if (parameter.Type.IsReferenceType)
                    indexGuard += $" && !object.ReferenceEquals({item}, global::System.Reflection.Missing.Value)";
            }
            access = receiver + "[" + string.Join(", ", property.Parameters.Select(p => $"({TypePlanEmitter.Name(p.Type)})key{p.Ordinal}")) + "]";
        }
        guard += (write ? " && !object.ReferenceEquals(value, global::System.Reflection.Missing.Value)" : "") + indexGuard +
            (property.IsStatic ? "" : boxed ? $" && target is {owner}" : $" && target is {owner} instance");
        string action = $"return {access};";
        if (write)
        {
            var nullable = property.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } named ? named.TypeArguments[0] : null;
            string pattern = PatternType(property.Type);
            action = $"if (value is {pattern} item) {{ {access} = item; return; }}";
            if (property.Type.IsReferenceType || nullable != null) action += $" if (value == null) {{ {access} = default!; return; }}";
        }

        return $"            {{ if ({guard}) {{ try {{ {action} }} catch (global::System.Exception error) {{ throw new global::System.Reflection.TargetInvocationException(error); }} }} }}";
    }

    private static bool CanBindIndexer(IPropertySymbol property)
    {
        foreach (var candidate in property.ContainingType.GetMembers().OfType<IPropertySymbol>())
        {
            if (!candidate.IsIndexer || candidate.ExplicitInterfaceImplementations.Length != 0)
                continue;
            // C# overload priority can beat an identity conversion. Constructed generics can also
            // collapse distinct metadata signatures into the same C# parameter list.
            if (candidate.GetAttributes().Any(a =>
                    a.AttributeClass?.ToDisplayString() == "System.Runtime.CompilerServices.OverloadResolutionPriorityAttribute") ||
                !SymbolEqualityComparer.Default.Equals(candidate, property) && candidate.Parameters.Length == property.Parameters.Length && candidate.Parameters.All(p =>
                    SymbolEqualityComparer.Default.Equals(p.Type, property.Parameters[p.Ordinal].Type)))
                return false;
        }
        return true;
    }

    private static string PatternType(ITypeSymbol type) => TypePlanEmitter.Name(
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type);
}
