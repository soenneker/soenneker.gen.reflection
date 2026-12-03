using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

[Generator]
public sealed class MemberAccessorsGenerator : IIncrementalGenerator
{
    private const string AttributeName = "Soenneker.Gen.Reflection.GenerateMemberAccessorsAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var calls = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is GenericNameSyntax,
            static (ctx, ct) =>
            {
                var name = (GenericNameSyntax)ctx.Node;
                var symbol = ctx.SemanticModel.GetSymbolInfo(name, ct).Symbol;
                var parameters = symbol switch
                {
                    IMethodSymbol m => m.OriginalDefinition.TypeParameters,
                    INamedTypeSymbol t => t.OriginalDefinition.TypeParameters,
                    _ => default
                };
                if (parameters.IsDefaultOrEmpty)
                    return default(System.Collections.Immutable.ImmutableArray<INamedTypeSymbol>);

                var models = System.Collections.Immutable.ImmutableArray.CreateBuilder<INamedTypeSymbol>();
                for (int i = 0; i < parameters.Length && i < name.TypeArgumentList.Arguments.Count; i++)
                {
                    if (parameters[i].GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == AttributeName) &&
                        ctx.SemanticModel.GetTypeInfo(name.TypeArgumentList.Arguments[i], ct).Type is INamedTypeSymbol model)
                        models.Add(model);
                }
                return models.ToImmutable();
            }).Where(static items => !items.IsDefaultOrEmpty);

        var literals = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is TypeOfExpressionSyntax { Parent: ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax } },
            static (ctx, ct) =>
            {
                var literal = (TypeOfExpressionSyntax)ctx.Node;
                var invocation = (InvocationExpressionSyntax)literal.Parent!.Parent!.Parent!;
                return ctx.SemanticModel.GetSymbolInfo(invocation, ct).Symbol is IMethodSymbol { Name: "GetPlan" } method &&
                       method.ContainingType.ToDisplayString() == "Soenneker.Gen.Reflection.GeneratedReflection"
                    ? ctx.SemanticModel.GetTypeInfo(literal.Type, ct).Type as INamedTypeSymbol : null;
            }).Where(static type => type != null);

        var source = context.CompilationProvider.Combine(calls.Collect().Combine(literals.Collect())).Select(static (input, ct) =>
        {
            var compilation = input.Left;
            var attributeType = compilation.GetTypeByMetadataName(AttributeName);
            if (attributeType == null)
                return null;
            var models = input.Right.Left.SelectMany(items => items).ToList();
            models.AddRange(input.Right.Right.OfType<INamedTypeSymbol>());
            foreach (var attribute in compilation.Assembly.GetAttributes())
            {
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType) &&
                    attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is INamedTypeSymbol model)
                    models.Add(model);
            }

            var registrations = new StringBuilder();
            var methods = new StringBuilder();
            var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            var expanded = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            var path = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            foreach (var model in models)
                Visit(model);

            void Visit(INamedTypeSymbol model)
            {
                ct.ThrowIfCancellationRequested();
                model = model.TupleUnderlyingType ?? model;
                if (!ReflectionSymbols.CanName(model, compilation) || !path.Add(model.OriginalDefinition))
                    return;
                for (var type = model; type != null && type.TypeKind is TypeKind.Class or TypeKind.Struct or TypeKind.Interface; type = type.BaseType)
                {
                    if (type.IsComImport || type.IsRefLikeType || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                        continue;
                    if (seen.Add(type))
                        TypePlanEmitter.Emit(methods, registrations, type, compilation, seen.Count);
                    if (!type.Locations.Any(l => l.IsInSource) || !expanded.Add(type))
                        continue;
                    foreach (var member in type.GetMembers())
                    {
                        if (member.IsStatic || member.DeclaredAccessibility != Accessibility.Public)
                            continue;
                        if (member is IPropertySymbol { IsIndexer: false } property)
                            VisitValue(property.Type);
                        else if (member is IFieldSymbol field)
                            VisitValue(field.Type);
                    }
                }
                path.Remove(model.OriginalDefinition);
            }

            void VisitValue(ITypeSymbol value)
            {
                if (value is IArrayTypeSymbol array)
                    VisitValue(array.ElementType);
                if (value is not INamedTypeSymbol named)
                    return;
                foreach (var argument in named.TypeArguments)
                    VisitValue(argument);
                if (named.Locations.Any(l => l.IsInSource))
                    Visit(named);
            }

            if (registrations.Length == 0)
                return null;

            return $$"""
                // <auto-generated/>
                #nullable enable
                using System;
                using System.Reflection;
                namespace Soenneker.Gen.Reflection
                {
                    internal static class GeneratedMemberRegistrations
                    {
                        [global::System.Runtime.CompilerServices.ModuleInitializer]
                        internal static void Register()
                        {
                {{registrations}}
                        }
                {{methods}}
                    }
                }
                """;
        });
        context.RegisterSourceOutput(source, static (output, code) =>
        {
            if (code != null)
                output.AddSource("GeneratedMemberRegistrations.g.cs", code);
        });
    }
}
