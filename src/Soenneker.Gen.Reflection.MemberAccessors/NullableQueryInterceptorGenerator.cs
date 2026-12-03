using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

[Generator]
public sealed class NullableQueryInterceptorGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var enabled = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.SoennekerReflectionInterceptTypeQueries", out var value) &&
            string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));
        var sites = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => node is InvocationExpressionSyntax
            { Expression: SimpleNameSyntax { Identifier.ValueText: "GetUnderlyingType" } or
                MemberAccessExpressionSyntax { Name.Identifier.ValueText: "GetUnderlyingType" } },
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static item => item.Right).Combine(context.CompilationProvider)
            .Select(static (item, ct) =>
            {
                var syntax = item.Left.Left;
                var model = item.Right.GetSemanticModel(syntax.SyntaxTree);
                if (model.GetOperation(syntax, ct) is not IInvocationOperation call || !call.TargetMethod.IsStatic ||
                    call.Arguments.Length != 1 || !SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType,
                        item.Right.GetSpecialType(SpecialType.System_Object).ContainingAssembly.GetTypeByMetadataName("System.Nullable")))
                    return null;
                if (call.Arguments[0].Value is ITypeOfOperation literal && literal.TypeOperand is not ITypeParameterSymbol) return null;
                if (TypeQueryInterceptorGenerator.StaticTypeQuery(call, model, ct) != null) return null;
                return InterceptionEmitter.Attribute(model, syntax, ct);
            }).Where(static site => site != null).Collect();

        var underlying = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) =>
            node is NullableTypeSyntax or GenericNameSyntax { Identifier.ValueText: "Nullable" }, static (ctx, _) => ctx.Node)
            .Combine(sites.Select(static (calls, _) => !calls.IsEmpty)).Where(static item => item.Right).Combine(context.CompilationProvider)
            .Select(static (item, ct) =>
            {
                var node = item.Left.Left;
                var model = item.Right.GetSemanticModel(node.SyntaxTree);
                if (model.GetTypeInfo(node, ct).Type is not INamedTypeSymbol
                    { IsUnboundGenericType: false, OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ||
                    !ReflectionSymbols.CanName(nullable, item.Right)) return null;
                return TypePlanEmitter.Name(nullable.TypeArguments[0]);
            }).Where(static type => type != null).Collect();

        context.RegisterSourceOutput(sites.Combine(underlying), static (output, item) =>
        {
            var types = item.Right.Distinct(StringComparer.Ordinal).ToArray();
            // A long chain of identity checks can cost more than the CLR on mixed or unknown inputs.
            if (types.Length is 0 or > 8 || item.Left.IsEmpty) return;
            var code = InterceptionEmitter.Begin("NullableQueries");
            foreach (var site in item.Left) code.AppendLine(site);
            code.AppendLine("        internal static global::System.Type? Underlying(global::System.Type nullableType) {");
            foreach (var type in types)
                code.AppendLine($"            if (object.ReferenceEquals(nullableType, typeof(global::System.Nullable<{type}>))) return typeof({type});");
            code.AppendLine("            return global::System.Nullable.GetUnderlyingType(nullableType); }");
            code.AppendLine("    } }");
            output.AddSource("GeneratedNullableQueryInterceptors.g.cs", code.ToString());
        });
    }
}
