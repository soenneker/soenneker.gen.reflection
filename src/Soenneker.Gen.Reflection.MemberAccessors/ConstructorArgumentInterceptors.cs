using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ConstructorArgumentInterceptors
{
    internal static void Register(IncrementalGeneratorInitializationContext context, IncrementalValueProvider<bool> enabled)
    {
        var calls = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "CreateInstance" }
                or SimpleNameSyntax { Identifier.ValueText: "CreateInstance" } },
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static item => item.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var syntax = input.Left.Left;
                var compilation = input.Right;
                var model = compilation.GetSemanticModel(syntax.SyntaxTree);
                if (model.GetOperation(syntax, ct) is not IInvocationOperation call ||
                    call.TargetMethod.Parameters.Length != 2 || call.TargetMethod.Parameters[1].Type is not IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Object } ||
                    !SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType,
                        compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly.GetTypeByMetadataName("System.Activator")))
                    return default;
                var operand = call.Arguments.First(a => a.Parameter!.Ordinal == 0).Value;
                var literal = operand as ITypeOfOperation;
                var body = literal?.TypeOperand is INamedTypeSymbol type ? ConstructorDispatchEmitter.Body(type, compilation) : null;
                if (literal != null && body == null) return default;
                var inferred = literal == null ? RuntimeTypeCandidates.Find(operand, model, ct).OfType<INamedTypeSymbol>()
                    .Select(t => (Type: TypePlanEmitter.Name(t), t.MetadataName, Body: ConstructorDispatchEmitter.Body(t, compilation)))
                    .Where(candidate => candidate.Body != null).ToArray() : default;
                return (Inferred: inferred, Body: body, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
            }).Where(static site => site.Attribute != null).Collect();

        context.RegisterSourceOutput(calls, static (output, sites) =>
        {
            if (sites.IsEmpty) return;
            var code = InterceptionEmitter.Begin("ConstructorArguments");
            int index = 0;
            var helpers = new Dictionary<string, int>();
            int Helper(string body)
            {
                if (!helpers.TryGetValue(body, out int id)) helpers.Add(body, id = helpers.Count);
                return id;
            }

            var dispatches = sites.Select(site =>
            {
                var checks = new StringBuilder();
                if (site.Body != null)
                    checks.AppendLine($"                if (arguments != null && Try{Helper(site.Body)}(arguments, out var value)) return value;");
                else if (site.Inferred != null)
                {
                    bool byName = site.Inferred.Length > 8;
                    if (byName) checks.AppendLine("                if (type?.GetType() == typeof(object).GetType()) switch (type.Name) {");
                    foreach (var bucket in site.Inferred.GroupBy(t => t.MetadataName))
                    {
                        if (byName) checks.AppendLine($"                case {SymbolDisplay.FormatLiteral(bucket.Key, true)}:");
                        foreach (var candidate in bucket)
                        {
                            int id = Helper(candidate.Body!);
                            checks.AppendLine($"                if (object.ReferenceEquals(type, typeof({candidate.Type})) && arguments != null && Try{id}(arguments, out var value{id})) return value{id};");
                        }
                        if (byName) checks.AppendLine("                    break;");
                    }
                    if (byName) checks.AppendLine("                }");
                }
                return (site.Attribute, Checks: checks.ToString(), Runtime: site.Body == null);
            });
            foreach (var group in dispatches.GroupBy(site => (site.Checks, site.Runtime)))
            {
                foreach (var site in group) code.AppendLine(site.Attribute);
                code.AppendLine($"        internal static object? Create{index++}([global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicConstructors)] global::System.Type type, params object?[]? arguments) {{");
                if (group.Key.Checks.Length != 0)
                {
                    code.AppendLine("            try {").Append(group.Key.Checks).AppendLine("            }");
                    code.AppendLine("            catch (global::System.Exception error) { throw new global::System.Reflection.TargetInvocationException(error); }");
                }
                if (group.Key.Runtime)
                    code.AppendLine("            if (global::Soenneker.Gen.Reflection.GeneratedReflection.TryActivate(type!, arguments, out var registered)) return registered;");
                code.AppendLine("            return global::System.Activator.CreateInstance(type!, arguments); }");
            }
            foreach (var helper in helpers)
            {
                code.AppendLine($"        private static bool Try{helper.Value}(object?[] arguments, out object? instance) {{");
                code.Append(helper.Key).AppendLine("        }");
            }
            code.AppendLine("    } }");
            output.AddSource("GeneratedConstructorArgumentInterceptors.g.cs", code.ToString());
        });
    }
}
