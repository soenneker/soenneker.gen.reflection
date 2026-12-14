using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class RuntimeModelDiscovery
{
    internal static IncrementalValueProvider<ImmutableArray<ITypeSymbol>> Create(IncrementalGeneratorInitializationContext context)
    {
        var calls = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax,
            static (ctx, ct) =>
            {
                if (ctx.SemanticModel.GetSymbolInfo(ctx.Node, ct).Symbol is not IMethodSymbol method ||
                    !(method.ReducedFrom ?? method).Parameters.Any(IsRelevant)) return default;

                var arguments = ctx.SemanticModel.GetOperation(ctx.Node, ct) switch
                {
                    IInvocationOperation invocation => invocation.Arguments,
                    IObjectCreationOperation creation => creation.Arguments,
                    _ => default
                };
                return arguments.IsDefaultOrEmpty ? default :
                    arguments.Where(a => a.Parameter != null && IsRelevant(a.Parameter)).ToImmutableArray();
            }).Where(static args => !args.IsDefaultOrEmpty);
        return calls.Collect().Select(static (sites, ct) => Resolve(sites, ct));
    }

    internal static IEnumerable<ITypeSymbol> Specializations(IEnumerable<ITypeSymbol> models, IEnumerable<ISymbol> constructions,
        Compilation compilation, CancellationToken ct)
    {
        var openModels = models.Where(m => ParameterOwner(m) != null).Distinct<ITypeSymbol>(SymbolEqualityComparer.Default).ToArray();
        if (openModels.Length == 0) return ImmutableArray<ITypeSymbol>.Empty;
        var observed = constructions.Where(m => !m.DeclaringSyntaxReferences.IsEmpty)
            .Distinct<ISymbol>(SymbolEqualityComparer.Default).ToLookup(m => m.OriginalDefinition, SymbolEqualityComparer.Default);
        var result = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        var path = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var model in openModels) Visit(model);
        return result;

        void Visit(ITypeSymbol model)
        {
            ct.ThrowIfCancellationRequested();
            var owner = ParameterOwner(model);
            if (owner == null || !path.Add(owner)) return;
            foreach (var construction in observed[owner])
            {
                var closed = ModelTypeArguments.Apply(model, construction, compilation);
                if (SymbolEqualityComparer.Default.Equals(closed, model)) continue;
                if (ParameterOwner(closed) == null) result.Add(closed);
                else Visit(closed);
            }
            path.Remove(owner);
        }
    }

    private static ISymbol? ParameterOwner(ITypeSymbol type)
    {
        if (type is ITypeParameterSymbol parameter) return parameter.ContainingSymbol.OriginalDefinition;
        if (type is IArrayTypeSymbol array) return ParameterOwner(array.ElementType);
        ISymbol? owner = null;
        for (var named = type as INamedTypeSymbol; named != null; named = named.ContainingType)
        {
            foreach (var argument in named.TypeArguments)
            {
                var candidate = ParameterOwner(argument);
                // A constructed method carries its declaring type arguments. Likewise a nested
                // type carries its outer arguments. Substitute the most specific frame together.
                if (candidate is IMethodSymbol) return candidate;
                if (candidate == null) continue;
                if (owner == null) owner = candidate;
                else
                    for (var outer = candidate.ContainingType; outer != null; outer = outer.ContainingType)
                        if (SymbolEqualityComparer.Default.Equals(outer.OriginalDefinition, owner))
                        {
                            owner = candidate;
                            break;
                        }
            }
        }
        return owner;
    }

    private static bool IsRelevant(IParameterSymbol parameter) =>
        parameter.Type is INamedTypeSymbol { MetadataName: "Type" } type && type.ContainingNamespace is { Name: "System", ContainingNamespace.IsGlobalNamespace: true } &&
        (!parameter.DeclaringSyntaxReferences.IsEmpty || RequestsModel(parameter));

    private static bool RequestsModel(IParameterSymbol parameter) =>
        parameter.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "Soenneker.Gen.Reflection.GenerateMemberAccessorsAttribute");

    private static ImmutableArray<ITypeSymbol> Resolve(ImmutableArray<ImmutableArray<IArgumentOperation>> sites, CancellationToken ct)
    {
        if (sites.IsDefaultOrEmpty) return ImmutableArray<ITypeSymbol>.Empty;
        var arguments = sites.SelectMany(site => site).ToLookup(a => a.Parameter!.OriginalDefinition, SymbolEqualityComparer.Default);
        var pending = new Queue<IParameterSymbol>();
        var visited = new HashSet<IParameterSymbol>(SymbolEqualityComparer.Default);
        var models = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var group in arguments)
            if (group.Key is IParameterSymbol p && RequestsModel(p)) Enqueue(p);

        // Walk only parameters that feed a generation request. Other Type arguments on the
        // same call are independent, including for recursive helpers and named arguments.
        while (pending.Count != 0)
        {
            ct.ThrowIfCancellationRequested();
            foreach (var argument in arguments[pending.Dequeue()])
                models.UnionWith(RuntimeTypeCandidates.Find(argument.Value, argument.SemanticModel!, ct, Enqueue));
        }
        return models.ToImmutableArray();

        void Enqueue(IParameterSymbol parameter)
        {
            if (visited.Add(parameter)) pending.Enqueue(parameter);
        }
    }
}
