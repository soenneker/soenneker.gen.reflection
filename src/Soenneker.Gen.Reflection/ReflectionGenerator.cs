using System.Collections.Immutable;
using System.Collections.Generic;
using System.Linq;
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
            static (node, _) => node is InvocationExpressionSyntax invocation && invocation.Expression switch
            {
                MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText == "GetTypeGen",
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText == "GetTypeGen",
                _ => false
            },
            static (ctx, _) => ExtractTypeSymbolFromGetTypeGenCall((InvocationExpressionSyntax)ctx.Node, ctx.SemanticModel))
            .Where(static type => type is not null);

        var types = calls.Collect().Combine(context.CompilationProvider)
            .SelectMany(static (input, ct) =>
            {
                var seen = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
                var ordered = ImmutableArray.CreateBuilder<ITypeSymbol>();
                void Add(ITypeSymbol? type)
                {
                    if (type is not null && seen.Add(type))
                        ordered.Add(type);
                }

                foreach (var type in input.Left)
                {
                    ct.ThrowIfCancellationRequested();
                    Add(type);
                }

                var compilation = input.Right;
                var system = compilation.GlobalNamespace.GetMembers("System").OfType<INamespaceSymbol>().FirstOrDefault();
                if (system is not null)
                {
                    var intType = compilation.GetSpecialType(SpecialType.System_Int32);
                    var stringType = compilation.GetSpecialType(SpecialType.System_String);
                    Add(intType);
                    Add(stringType);
                    Add(system.GetTypeMembers("DateTime").FirstOrDefault());
                    Add(system.GetTypeMembers("TimeSpan").FirstOrDefault());
                    Add(compilation.CreateArrayTypeSymbol(intType));
                    Add(compilation.CreateArrayTypeSymbol(stringType));
                }
                return ordered.ToImmutable();
            })
            .WithComparer<ITypeSymbol>(SymbolEqualityComparer.IncludeNullability)
            .WithTrackingName("ReflectionTypes");

        context.RegisterSourceOutput(types, static (spc, type) => TypeInfoEmitter.EmitTypeInfoGenFile(spc, type));
        var members = types.Select(static (type, _) => ExtensionsEmitter.BuildMember(type));
        context.RegisterSourceOutput(members.Collect(), static (spc, entries) => ExtensionsEmitter.EmitExtensionsFile(spc, entries));
    }

    private static ITypeSymbol? ExtractTypeSymbolFromGetTypeGenCall(InvocationExpressionSyntax invocation, SemanticModel semanticModel)
    {
        if (invocation.Expression is MemberAccessExpressionSyntax memberAccess)
        {
            ExpressionSyntax expression = memberAccess.Expression;
            
            // Handle generic method calls like obj.GetTypeGen<T>()
            if (memberAccess.Name is GenericNameSyntax genericName)
            {
                if (genericName.TypeArgumentList?.Arguments.Count > 0)
                {
                    TypeSyntax typeArg = genericName.TypeArgumentList.Arguments[0];
                    return semanticModel.GetTypeInfo(typeArg).Type;
                }
            }
            
            // Handle instance calls like obj.GetTypeGen()
            TypeInfo typeInfo = semanticModel.GetTypeInfo(expression);
            return typeInfo.Type;
        }
        else if (invocation.Expression is IdentifierNameSyntax identifierName)
        {
            // Handle static method calls like GetTypeGen<T>()
            if (identifierName.Identifier.ValueText == "GetTypeGen")
            {
                ISymbol? symbol = semanticModel.GetSymbolInfo(identifierName).Symbol;
                if (symbol is IMethodSymbol methodSymbol && methodSymbol.IsGenericMethod)
                {
                    ImmutableArray<ITypeSymbol> typeArgs = methodSymbol.TypeArguments;
                    if (typeArgs.Length > 0)
                    {
                        return typeArgs[0];
                    }
                }
            }
        }
        return null;
    }

}
