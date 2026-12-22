using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class GenericLookupDiscovery
{
    internal static IMethodSymbol? Resolve(GeneratorSyntaxContext context, System.Threading.CancellationToken ct)
    {
        if (context.SemanticModel.GetOperation((InvocationExpressionSyntax)context.Node, ct) is not IInvocationOperation call ||
            !call.TargetMethod.IsStatic || call.TargetMethod.ContainingType.ToDisplayString() != "Soenneker.Gen.Reflection.GeneratedReflection" ||
            call.Arguments.Length is not (3 or 4 or 5))
            return null;

        // Named arguments may be evaluated in a different order from the method signature.
        var inputs = MemberAccessorsGenerator.InParameterOrder(call.Arguments);
        if (inputs[0].Value is not ITypeOfOperation { TypeOperand: INamedTypeSymbol owner } || inputs[1].Value.ConstantValue is not { HasValue: true, Value: string name })
            return null;
        var compilation = context.SemanticModel.Compilation;
        if (!ReflectionSymbols.CanName(owner, compilation)) return null;
        var generic = inputs[2].Value is ITypeOfOperation one ? new[] { one.TypeOperand } : TypeList(inputs[2].Value);
        var parameters = inputs.Length != 4 ? System.Array.Empty<ITypeSymbol>() : TypeList(inputs[3].Value);
        if (generic == null || generic.Length == 0 || parameters == null ||
            generic.Any(t => !MemberAccessorsGenerator.DispatchArgument(t, compilation)))
            return null;

        IMethodSymbol? match = null;
        foreach (var definition in owner.GetMembers(name).OfType<IMethodSymbol>())
        {
            if (definition.Arity != generic.Length || definition.Parameters.Length != parameters.Length ||
                definition.DeclaredAccessibility != Accessibility.Public || definition.MethodKind != MethodKind.Ordinary ||
                definition.TypeParameters.Any(t => !GenericConstraints.Accepts(t, generic[t.Ordinal], compilation)))
                continue;
            var method = definition.Construct(generic);
            if (method.Parameters.Any(p => p.RefKind != RefKind.None) ||
                !method.Parameters.Select(p => p.Type).SequenceEqual(parameters, SymbolEqualityComparer.Default)) continue;
            if (match != null) return null;
            match = method;
        }
        if (match == null) return null;
        // The emitted direct C# call must select the same overload as the exact reflection signature.
        string receiver = match.IsStatic ? TypePlanEmitter.Name(owner) : $"default({TypePlanEmitter.Name(owner)})!";
        string typeArguments = string.Join(", ", generic.Select(TypePlanEmitter.Name));
        string arguments = string.Join(", ", parameters.Select(p => $"default({TypePlanEmitter.Name(p)})!"));
        var expression = SyntaxFactory.ParseExpression($"{receiver}.@{match.Name}<{typeArguments}>({arguments})");
        var bound = context.SemanticModel.GetSpeculativeSymbolInfo(context.Node.SpanStart, expression, SpeculativeBindingOption.BindAsExpression).Symbol;
        return SymbolEqualityComparer.Default.Equals(bound, match) ? match : null;
    }

    internal static ITypeSymbol[]? ObservedArguments(IOperation value, Compilation compilation, System.Threading.CancellationToken ct)
    {
        var visited = new System.Collections.Generic.HashSet<ISymbol>(SymbolEqualityComparer.Default);
        while (true)
        {
            if (MethodInvokeQueryEmitter.ExactTypes(value, compilation) is { } types) return types;
            ISymbol? storage = value switch
            {
                ILocalReferenceOperation local => local.Local,
                IFieldReferenceOperation field => field.Field,
                _ => null
            };
            if (storage == null || !visited.Add(storage) || storage.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(ct)
                is not VariableDeclaratorSyntax { Initializer.Value: { } initializer } ||
                compilation.GetSemanticModel(initializer.SyntaxTree).GetOperation(initializer, ct) is not { } origin) return null;
            value = origin;
        }
    }

    internal static IMethodSymbol? FromDescriptor(IInvocationOperation close, Compilation compilation, System.Threading.CancellationToken ct)
    {
        return close.Arguments.Length == 1 && ObservedArguments(close.Arguments[0].Value, compilation, ct) is { } arguments &&
            MemberLookupOrigin.Find(close.Instance, compilation, ct) is { } lookup ? FromLookup(lookup, arguments, compilation, ct) : null;
    }

    internal static IMethodSymbol? FromLookup(IInvocationOperation lookup, ITypeSymbol[] arguments, Compilation compilation, System.Threading.CancellationToken ct)
    {
        if (arguments.Length == 0 || arguments.Any(t => !MemberAccessorsGenerator.DispatchArgument(t, compilation)) ||
            lookup is not { TargetMethod.Name: "GetMethod", Instance: ITypeOfOperation { TypeOperand: INamedTypeSymbol owner } } ||
            lookup.TargetMethod.ContainingType.ToDisplayString() != "System.Type" ||
            MemberLookupQueryEmitter.FindLookupMatches(lookup, owner, compilation, ct) is not { Count: 1 } matches ||
            matches[0] is not IMethodSymbol { MethodKind: MethodKind.Ordinary } definition || definition.Arity != arguments.Length ||
            definition.ContainingType.GetMembers(definition.Name).Length != 1 ||
            definition.TypeParameters.Any(p => !GenericConstraints.Accepts(p, arguments[p.Ordinal], compilation))) return null;
        return definition.Construct(arguments);
    }

    private static ITypeSymbol[]? TypeList(IOperation value)
    {
        while (value is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion)
            value = conversion.Operand;
        if (value is IFieldReferenceOperation field && field.Field.Name == "EmptyTypes" && field.Field.ContainingType.ToDisplayString() == "System.Type")
            return System.Array.Empty<ITypeSymbol>();
        var items = value switch
        {
            IArrayCreationOperation { Initializer: { } init } => init.ElementValues,
            ICollectionExpressionOperation collection => collection.Elements,
            _ => default
        };
        if (items.IsDefault || items.Any(i => i is not ITypeOfOperation)) return null;
        return items.Cast<ITypeOfOperation>().Select(i => i.TypeOperand).ToArray();
    }
}
