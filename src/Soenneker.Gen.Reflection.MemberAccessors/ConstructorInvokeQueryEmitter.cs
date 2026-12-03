using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ConstructorInvokeQueryEmitter
{
    internal static string? Body(IInvocationOperation call, Compilation compilation, CancellationToken ct)
    {
        bool explicitBinder = call.Arguments.Length == 4;
        var framework = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        if ((!explicitBinder && call.Arguments.Length != 1) || !SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType,
            framework.GetTypeByMetadataName("System.Reflection.ConstructorInfo")) ||
            MemberLookupOrigin.Find(call.Instance, compilation, ct) is not { TargetMethod.Name: "GetConstructor", Instance: not null } lookup ||
            !SymbolEqualityComparer.Default.Equals(lookup.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Type"))) return null;

        string binderGuard = "";
        string parameters = "object?[]? args";
        string arguments = "args";
        string filter = "";
        if (explicitBinder)
        {
            if (framework.GetTypeByMetadataName("System.Reflection.BindingFlags")?.GetMembers("DoNotWrapExceptions").Length != 1) return null;
            const string noWrap = "global::System.Reflection.BindingFlags.DoNotWrapExceptions";
            binderGuard = $" && binder == null && culture == null && (invokeAttr & ~{noWrap}) == 0";
            filter = $" when ((invokeAttr & {noWrap}) == 0)";
            parameters = "global::System.Reflection.BindingFlags invokeAttr, global::System.Reflection.Binder? binder, object?[]? args, global::System.Globalization.CultureInfo? culture";
            arguments = "invokeAttr, binder, args, culture";
        }
        string? branches = MemberLookupOrigin.DescriptorBranches(lookup, compilation, ct, "ctor",
            (type, guard) => Branch(lookup, type, compilation, ct, guard + binderGuard, filter));
        return branches == null ? null : $"object $method(this global::System.Reflection.ConstructorInfo ctor, {parameters}) {{\n" +
            branches + $"            return ctor!.Invoke({arguments}); }}";
    }

    private static string? Branch(IInvocationOperation lookup, INamedTypeSymbol type, Compilation compilation, CancellationToken ct,
        string guard, string filter)
    {
        if (type.IsAbstract || type.IsRefLikeType ||
            FindConstructor(lookup, type, compilation, ct) is not { } ctor) return null;
        if (ctor.DeclaredAccessibility != Accessibility.Public || ctor.HasUnsupportedMetadata || ctor.IsVararg ||
            ReflectionSymbols.IsObsolete(ctor) || ctor.Parameters.Any(p => p.Type.IsRefLikeType || p.IsOptional || p.IsParams)) return null;
        if (!ctor.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute"))
            for (var owner = type; owner != null; owner = owner.BaseType)
                if (owner.GetMembers().Any(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true })) return null;

        var guards = new List<string> { guard };
        guards.Add(ctor.Parameters.Length == 0 ? "(args == null || args.Length == 0)" : $"args is {{ Length: {ctor.Parameters.Length} }}");
        var values = new List<string>();
        foreach (var parameter in ctor.Parameters)
        {
            string item = "item" + parameter.Ordinal;
            var pattern = parameter.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
                ? nullable.TypeArguments[0] : parameter.Type;
            guards.Add($"args[{parameter.Ordinal}] is {TypePlanEmitter.Name(pattern)} {item}");
            if (parameter.Type.IsReferenceType) guards.Add($"!object.ReferenceEquals({item}, global::System.Type.Missing)");
            values.Add($"({TypePlanEmitter.Name(parameter.Type)}){item}");
        }
        return $"            {{ if ({string.Join(" && ", guards)}) {{ try {{ return new {TypePlanEmitter.Name(type)}({string.Join(", ", values)}); }} " +
            $"catch (global::System.Exception error){filter} {{ throw new global::System.Reflection.TargetInvocationException(error); }} }} }}\n";

    }

    internal static IMethodSymbol? FindConstructor(IInvocationOperation lookup, INamedTypeSymbol type, Compilation compilation, CancellationToken ct)
    {
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct) || type.IsComImport || type.HasUnsupportedMetadata ||
            type.DeclaringSyntaxReferences.Any(r => r.GetSyntax(ct) is TypeDeclarationSyntax d && d.Modifiers.Any(SyntaxKind.PartialKeyword))) return null;

        var args = lookup.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        if (args.Length is not (1 or 2) || args[args.Length - 1].Parameter?.Type is not IArrayTypeSymbol array ||
            !SymbolEqualityComparer.Default.Equals(array.ElementType, lookup.TargetMethod.ContainingType)) return null;
        BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
        if (args.Length == 2)
        {
            if (args[0].Value.ConstantValue is not { HasValue: true, Value: int bits }) return null;
            flags = (BindingFlags)bits;
            if ((flags & (BindingFlags.Instance | BindingFlags.Static)) != BindingFlags.Instance) return null;
        }
        if (!SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) &&
            (flags & (BindingFlags.Public | BindingFlags.NonPublic)) != BindingFlags.Public) return null;
        var signature = MethodInvokeQueryEmitter.ExactTypes(args[args.Length - 1].Value, compilation);
        if (signature == null || signature.Any(t => !ReflectionSymbols.CanName(t, compilation))) return null;
        if (type.InstanceConstructors.Any(c => c.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() ==
            "System.Runtime.CompilerServices.OverloadResolutionPriorityAttribute"))) return null;
        var matches = type.InstanceConstructors.Where(c => (flags & (c.DeclaredAccessibility == Accessibility.Public ? BindingFlags.Public : BindingFlags.NonPublic)) != 0 &&
            c.Parameters.Length == signature.Length && c.Parameters.All(p =>
                p.RefKind == RefKind.None && SymbolEqualityComparer.Default.Equals(p.Type, signature[p.Ordinal]))).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
}
