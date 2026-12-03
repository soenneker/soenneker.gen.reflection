using System.Collections.Immutable;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Soenneker.Gen.Reflection.Emitters;

namespace Soenneker.Gen.Reflection;

/// <summary>
/// Represents the reflection generator.
/// </summary>
[Generator]
public sealed class ReflectionGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        RuntimeAccessEmitter.Register(context);
        context.RegisterSourceOutput(context.CompilationProvider.Select(static (_, _) => true),
            static (spc, _) => TypeDefinitionsEmitter.Emit(spc));

        var calls = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member }
                                && member.Name.Identifier.ValueText == "GetTypeGen",
            static (ctx, ct) => GetRequestedType((InvocationExpressionSyntax)ctx.Node, ctx.SemanticModel, ct));

        var types = calls.Collect().Combine(context.CompilationProvider)
            .SelectMany(static (input, ct) => CollectTypes(input.Left, input.Right, ct))
            .WithComparer<ITypeSymbol>(SymbolEqualityComparer.IncludeNullability)
            .WithTrackingName("ReflectionTypes");

        context.RegisterSourceOutput(types, static (spc, type) => TypeInfoEmitter.EmitTypeInfoGenFile(spc, type));
        var members = types.Select(static (type, _) => ExtensionsEmitter.BuildMember(type));
        context.RegisterSourceOutput(members.Collect(), static (spc, entries) => ExtensionsEmitter.EmitExtensionsFile(spc, entries));
    }

    private static ITypeSymbol? GetRequestedType(InvocationExpressionSyntax call, SemanticModel model, CancellationToken ct)
    {
        var member = (MemberAccessExpressionSyntax)call.Expression;
        var target = member.Name is GenericNameSyntax generic ? generic.TypeArgumentList.Arguments[0] : member.Expression;
        return model.GetTypeInfo(target, ct).Type;
    }

    private static ImmutableArray<ITypeSymbol> CollectTypes(ImmutableArray<ITypeSymbol?> calls, Compilation compilation, CancellationToken ct)
    {
        var seen = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        var types = ImmutableArray.CreateBuilder<ITypeSymbol>();

        void Add(ITypeSymbol? type)
        {
            if (type is not null && seen.Add(type))
                types.Add(type);
        }

        foreach (var type in calls)
        {
            ct.ThrowIfCancellationRequested();
            Add(type);
        }

        var integer = compilation.GetSpecialType(SpecialType.System_Int32);
        var text = compilation.GetSpecialType(SpecialType.System_String);
        Add(integer);
        Add(text);
        Add(compilation.GetSpecialType(SpecialType.System_DateTime));
        Add(compilation.GetTypeByMetadataName("System.TimeSpan"));
        Add(compilation.CreateArrayTypeSymbol(integer));
        Add(compilation.CreateArrayTypeSymbol(text));
        return types.ToImmutable();
    }
}
