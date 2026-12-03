using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

[Generator]
public sealed class RuntimeInterfaceQueryGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var enabled = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.SoennekerReflectionInterceptTypeQueries", out var value) &&
            string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));

        var sites = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => node is InvocationExpressionSyntax
            { Expression: MemberAccessExpressionSyntax { Expression: not (BaseExpressionSyntax or TypeOfExpressionSyntax), Name.Identifier.ValueText: "GetInterface" }
                or MemberBindingExpressionSyntax { Name.Identifier.ValueText: "GetInterface" } },
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static input => input.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var syntax = input.Left.Left;
                var model = input.Right.GetSemanticModel(syntax.SyntaxTree);
                if (model.GetOperation(syntax, ct) is not IInvocationOperation call || call.Instance is ITypeOfOperation ||
                    !SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType,
                        input.Right.GetSpecialType(SpecialType.System_Object).ContainingAssembly.GetTypeByMetadataName("System.Type")))
                    return default;
                var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
                bool flag = args.Length == 2;
                if (args[0].Value.ConstantValue is not { HasValue: true, Value: string name } || !InterfaceQueryEmitter.OrdinaryName(name) ||
                    flag && args[1].Value.ConstantValue is { HasValue: true, Value: true }) return default;
                var misses = RuntimeTypeCandidates.Find(call.Instance, model, ct).OfType<INamedTypeSymbol>()
                    .Where(t => ReflectionSymbols.CanName(t, input.Right) && InterfaceQueryEmitter.CompleteHierarchy(t, input.Right) &&
                                !InterfaceQueryEmitter.Candidates(t).ContainsKey(name)).Take(8).ToArray();
                return (Name: name, Flag: flag, Misses: misses, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
            }).Where(static site => site.Attribute != null).Collect();

        var candidates = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => node is TypeDeclarationSyntax { BaseList: not null } or TypeOfExpressionSyntax,
            static (ctx, _) => ctx.Node).Combine(sites.Select(static (calls, _) => !calls.IsEmpty))
            .Where(static item => item.Right).Combine(context.CompilationProvider).Select(static (input, ct) =>
            {
                var node = input.Left.Left;
                var model = input.Right.GetSemanticModel(node.SyntaxTree);
                var type = node is TypeDeclarationSyntax declared ? model.GetDeclaredSymbol(declared, ct) :
                    model.GetTypeInfo(((TypeOfExpressionSyntax)node).Type, ct).Type as INamedTypeSymbol;
                return type != null && !type.AllInterfaces.IsEmpty && ReflectionSymbols.CanName(type, input.Right) &&
                    InterfaceQueryEmitter.CompleteHierarchy(type, input.Right) ? type : null;
            }).Where(static type => type != null).Collect();

        context.RegisterSourceOutput(sites.Combine(candidates).Combine(context.CompilationProvider), static (output, input) =>
        {
            if (input.Left.Left.IsEmpty) return;
            var types = input.Left.Right.OfType<INamedTypeSymbol>().Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                .Select(t => (Type: t, Interfaces: InterfaceQueryEmitter.Candidates(t))).ToArray();
            var code = InterceptionEmitter.Begin("RuntimeInterfaceQueries");
            int index = 0;
            const string preserve = "global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.Interfaces)";
            foreach (var group in input.Left.Left.GroupBy(c => (c.Name, c.Flag)))
            {
                var (name, flag) = group.Key;
                var matchesByType = types.Where(t => t.Interfaces.TryGetValue(name, out var matches) && matches.Count == 1 &&
                    ReflectionSymbols.CanName(matches[0], input.Right))
                    .Select(t => (t.Type, Result: $"typeof({TypePlanEmitter.Name(t.Interfaces[name][0])})"))
                    .Concat(group.SelectMany(site => site.Misses!).Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                        .Select(t => (Type: t, Result: "null"))).ToArray();
                if (matchesByType.Length == 0) continue;
                foreach (var site in group) code.AppendLine(site.Attribute);
                code.AppendLine($"        [return: {preserve}]");
                code.AppendLine($"        internal static global::System.Type? Query{index++}([{preserve}] this global::System.Type receiver, string name{(flag ? ", bool ignoreCase" : "")}) {{");
                bool partition = matchesByType.Length > 8;
                if (flag) code.AppendLine("            if (!ignoreCase) {");
                if (partition) code.AppendLine("            if (receiver?.GetType() == typeof(object).GetType()) switch (receiver.Name) {");
                foreach (var bucket in matchesByType.GroupBy(t => t.Type.MetadataName))
                {
                    if (partition) code.AppendLine($"            case {SymbolDisplay.FormatLiteral(bucket.Key, true)}:");
                    foreach (var hit in bucket)
                        code.AppendLine($"                if (object.ReferenceEquals(receiver, typeof({TypePlanEmitter.Name(hit.Type)}))) return {hit.Result};");
                    if (partition) code.AppendLine("                break;");
                }
                if (partition) code.AppendLine("            }");
                if (flag) code.AppendLine("            }");
                code.AppendLine($"            return receiver!.GetInterface(name{(flag ? ", ignoreCase" : "")}); }}");
            }
            if (index == 0) return;
            code.AppendLine("    } }");
            output.AddSource("GeneratedRuntimeInterfaceQueries.g.cs", code.ToString());
        });
    }
}
