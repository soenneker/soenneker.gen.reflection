using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class GenericBridgeDiscovery
{
    internal static ImmutableArray<IMethodSymbol> Resolve(GeneratorSyntaxContext context, CancellationToken ct)
    {
        var syntax = (InvocationExpressionSyntax)context.Node;
        var model = context.SemanticModel;
        if (model.GetSymbolInfo(syntax, ct).Symbol is not IMethodSymbol { IsGenericMethod: false, Parameters.Length: 1 } target ||
            !MemberAccessorsGenerator.IsDispatch(target) ||
            !SymbolEqualityComparer.Default.Equals(target.Parameters[0].Type,
                model.Compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly.GetTypeByMetadataName("System.Type")))
            return default;

        var peer = target.ContainingType.GetMembers(target.Name).OfType<IMethodSymbol>().FirstOrDefault(m =>
            m.Arity == 1 && m.Parameters.IsEmpty && m.IsStatic == target.IsStatic && m.DeclaredAccessibility == Accessibility.Public &&
            MemberAccessorsGenerator.IsDispatch(m));
        if (peer == null) return default;

        var result = ImmutableArray.CreateBuilder<IMethodSymbol>();
        var argument = model.GetOperation(syntax.ArgumentList.Arguments[0].Expression, ct);
        // Values computed elsewhere can still use the assembly's explicitly registered models.
        if (argument is not ITypeOfOperation) result.Add(peer);
        foreach (var type in RuntimeTypeCandidates.Find(argument, model, ct))
            if (MemberAccessorsGenerator.DispatchArgument(type, model.Compilation) &&
                GenericConstraints.Accepts(peer.TypeParameters[0], type, model.Compilation))
                result.Add(peer.Construct(type));
        return result.ToImmutable();
    }
}
