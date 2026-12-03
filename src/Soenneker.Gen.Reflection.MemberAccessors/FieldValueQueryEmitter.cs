using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class FieldValueQueryEmitter
{
    internal static string? Body(IInvocationOperation call, Compilation compilation, CancellationToken ct)
    {
        bool write = call.TargetMethod.Name == "SetValue";
        if (call.Arguments.Length != (write ? 2 : 1) ||
            MemberLookupOrigin.Find(call.Instance, compilation, ct) is not { TargetMethod.Name: "GetField", Instance: not null } lookup)
            return null;
        var framework = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        if (!SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Reflection.FieldInfo")) ||
            !SymbolEqualityComparer.Default.Equals(lookup.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Type")) ||
            !MemberLookupQueryEmitter.TryReadLookup(lookup, out var name, out var flags)) return null;
        string? branches = MemberLookupOrigin.DescriptorBranches(lookup, compilation, ct, "field",
            (type, guard) => Branch(type, name, flags, compilation, ct, guard, write));
        if (branches == null) return null;
        string signature = "this global::System.Reflection.FieldInfo field, object? target" + (write ? ", object? value" : "");
        return $"{(write ? "void" : "object?")} $method({signature}) {{\n" + branches +
            $"\n            {(write ? "" : "return ")}field!.{call.TargetMethod.Name}(target{(write ? ", value" : "")}); }}";
    }

    private static string? Branch(INamedTypeSymbol type, string name, System.Reflection.BindingFlags flags, Compilation compilation,
        CancellationToken ct, string guard, bool write)
    {
        if (MemberLookupQueryEmitter.FindMatches(type, name, "GetField", flags, compilation, ct, allowReferenced: true) is not { Count: 1 } matches ||
            matches[0] is not IFieldSymbol { IsFixedSizeBuffer: false, RefKind: RefKind.None } field ||
            field.HasUnsupportedMetadata || !field.CanBeReferencedByName || field.Type.IsRefLikeType || field.ContainingType.IsRefLikeType ||
            !ReflectionSymbols.CanName(field.ContainingType, compilation) || !ReflectionSymbols.CanName(field.Type, compilation) ||
            ReflectionSymbols.IsObsolete(field) || write && (field.IsReadOnly || field.IsConst) ||
            field.IsConst && field.Type.SpecialType == SpecialType.System_Decimal) return null;

        string owner = TypePlanEmitter.Name(field.ContainingType);
        if (!SymbolEqualityComparer.Default.Equals(field.ContainingAssembly, compilation.Assembly))
        {
            // C# inlines constants from the compile-time reference assembly.
            if (field.IsConst || field.ContainingType.GetMembers(field.Name).Length != 1) return null;
            guard += $" && object.ReferenceEquals(field!.DeclaringType, typeof({owner}))";
        }
        string receiver = field.IsStatic ? owner : "instance";
        if (!field.IsStatic)
        {
            if (field.ContainingType.IsValueType)
            {
                if (!ReflectionSymbols.CanUnbox(compilation)) return null;
                guard += $" && target is {owner}";
                receiver = $"global::System.Runtime.CompilerServices.Unsafe.Unbox<{owner}>(target!)";
            }
            else guard += $" && target is {owner} instance";
        }
        string access = receiver + ".@" + field.Name;
        string action = $"return {access};";
        if (write)
        {
            var pattern = field.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ?
                nullable.TypeArguments[0] : field.Type;
            action = $"if (value is {TypePlanEmitter.Name(pattern)} item) {{ {access} = item; return; }} if (value is null) {{ {access} = default!; return; }}";
        }
        // Reflection wraps failures from a static field's type initializer.
        if (field.IsStatic && !field.IsConst)
            action = $"try {{ {action} }} catch (global::System.TypeInitializationException error) {{ throw new global::System.Reflection.TargetInvocationException(error); }}";
        return $"            {{ if ({guard}) {{ {action} }} }}";
    }
}
