using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class MethodInvokeQueryEmitter
{
    internal static string? Body(IInvocationOperation call, Compilation compilation, CancellationToken ct)
    {
        var framework = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        bool explicitBinder = call.Arguments.Length == 5;
        if ((!explicitBinder && call.Arguments.Length != 2) || !SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType,
            framework.GetTypeByMetadataName("System.Reflection.MethodBase")) ||
            MemberLookupOrigin.Find(call.Instance, compilation, ct) is not { TargetMethod.Name: "GetMethod", Instance: not null } lookup ||
            !SymbolEqualityComparer.Default.Equals(lookup.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Type"))) return null;

        string binderGuard = "";
        string parameters = "object? target, object?[]? args";
        string arguments = "target, args";
        string? wrapFilter = null;
        if (explicitBinder)
        {
            var bindingFlags = framework.GetTypeByMetadataName("System.Reflection.BindingFlags");
            if (bindingFlags?.GetMembers("DoNotWrapExceptions").Length != 1) return null;
            const string noWrap = "global::System.Reflection.BindingFlags.DoNotWrapExceptions";
            binderGuard = $"binder == null && culture == null && (invokeAttr & ~{noWrap}) == 0 && ";
            wrapFilter = $"(invokeAttr & {noWrap}) == 0";
            parameters = "object? target, global::System.Reflection.BindingFlags invokeAttr, global::System.Reflection.Binder? binder, object?[]? args, global::System.Globalization.CultureInfo? culture";
            arguments = "target, invokeAttr, binder, args, culture";
        }
        string? branches = MemberLookupOrigin.DescriptorBranches(lookup, compilation, ct, "method",
            (type, guard) => Branch(lookup, type, compilation, ct, guard + " && " + binderGuard, wrapFilter));
        return branches == null ? null : $"object? $method(this global::System.Reflection.MethodBase method, {parameters}) {{\n" +
            branches + $"            return method!.Invoke({arguments}); }}";
    }

    private static string? Branch(IInvocationOperation lookup, INamedTypeSymbol type, Compilation compilation, CancellationToken ct,
        string guard, string? wrapFilter)
    {
        var matches = MemberLookupQueryEmitter.FindLookupMatches(lookup, type, compilation, ct, allowReferenced: true);
        if (matches is not { Count: 1 } || matches[0] is not IMethodSymbol selected) return null;
        var owner = selected.ContainingType;
        var overloads = owner.GetMembers(selected.Name);
        if (owner.TypeKind is not (TypeKind.Class or TypeKind.Struct) || owner.IsRefLikeType || !ReflectionSymbols.CanName(owner, compilation) ||
            owner.IsGenericType && overloads.Length != 1 || overloads.OfType<IMethodSymbol>().Any(m => m.GetAttributes().Any(a =>
                a.AttributeClass?.ToDisplayString() == "System.Runtime.CompilerServices.OverloadResolutionPriorityAttribute"))) return null;

        if (selected.HasUnsupportedMetadata) return null;
        if (!SymbolEqualityComparer.Default.Equals(owner.ContainingAssembly, compilation.Assembly))
            guard += $"object.ReferenceEquals(method!.DeclaringType, typeof({TypePlanEmitter.Name(owner)})) && ";
        return InvokeMemberInterceptors.MethodBranches(new[] { selected }, TypePlanEmitter.Name(owner), guard, compilation, wrapFilter);
    }

    internal static ITypeSymbol[]? ExactTypes(IOperation value, Compilation compilation)
    {
        while (value is IConversionOperation { OperatorMethod: null } conversion) value = conversion.Operand;
        var framework = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        var runtimeType = framework.GetTypeByMetadataName("System.Type");
        if (value is IFieldReferenceOperation { Field.Name: "EmptyTypes" } field &&
            SymbolEqualityComparer.Default.Equals(field.Field.ContainingType, runtimeType))
            return System.Array.Empty<ITypeSymbol>();
        if (value is IInvocationOperation { TargetMethod.Name: "Empty", TargetMethod.IsStatic: true } empty &&
            empty.TargetMethod.ContainingType.SpecialType == SpecialType.System_Array &&
            empty.TargetMethod.TypeArguments.Length == 1 && SymbolEqualityComparer.Default.Equals(empty.TargetMethod.TypeArguments[0], runtimeType))
            return System.Array.Empty<ITypeSymbol>();
        if (value is IArrayCreationOperation { Initializer: null, DimensionSizes.Length: 1 } array &&
            array.DimensionSizes[0].ConstantValue is { HasValue: true, Value: 0 })
            return System.Array.Empty<ITypeSymbol>();
        var elements = value switch
        {
            ICollectionExpressionOperation collection => collection.Elements,
            IArrayCreationOperation { Initializer: { } initializer } => initializer.ElementValues,
            _ => default
        };
        return !elements.IsDefault && elements.All(item => item is ITypeOfOperation)
            ? elements.Cast<ITypeOfOperation>().Select(item => item.TypeOperand).ToArray() : null;
    }
}
