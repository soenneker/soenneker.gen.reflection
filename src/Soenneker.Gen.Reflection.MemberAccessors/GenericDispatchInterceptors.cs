using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class GenericDispatchInterceptors
{
    internal static void Register(IncrementalGeneratorInitializationContext context,
        IncrementalValueProvider<ImmutableArray<ISymbol>> owners, IncrementalValueProvider<ImmutableArray<IMethodSymbol?>> methods)
    {
        var enabled = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.SoennekerReflectionInterceptGenericDispatch", out var value) &&
            string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));
        var sites = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => node is
            InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1 },
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static item => item.Right).Combine(context.CompilationProvider)
            .Select(static (item, ct) =>
            {
                var syntax = item.Left.Left;
                var model = item.Right.GetSemanticModel(syntax.SyntaxTree);
                if (model.GetSymbolInfo(syntax, ct).Symbol is not IMethodSymbol { MethodKind: MethodKind.Ordinary, Parameters.Length: 1 } target ||
                    target.IsGenericMethod || target.IsVirtual || target.IsOverride || target.IsAbstract || target.IsExtensionMethod ||
                    target.Parameters[0].Type.ToDisplayString() != "System.Type" || target.Parameters[0].RefKind != RefKind.None ||
                    target.ReturnType.SpecialType != SpecialType.System_Object || target.ReturnsByRef || target.ReturnsByRefReadonly ||
                    target.ContainingType.TypeKind != TypeKind.Class || !ReflectionSymbols.CanName(target.ContainingType, item.Right) ||
                    !item.Right.IsSymbolAccessibleWithin(target, item.Right.Assembly) || ReflectionSymbols.IsObsolete(target) ||
                    !target.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "Soenneker.Gen.Reflection.GenerateGenericDispatchAttribute" &&
                        a.NamedArguments.Any(pair => pair.Key == "AllowDirectCall" && pair.Value.Value is true)))
                    return default;
                var peer = target.ContainingType.GetMembers(target.Name).OfType<IMethodSymbol>().FirstOrDefault(m =>
                    m.Arity == 1 && m.Parameters.IsEmpty && m.IsStatic == target.IsStatic && m.DeclaredAccessibility == Accessibility.Public &&
                    !m.ReturnsByRef && !m.ReturnsByRefReadonly && SymbolEqualityComparer.Default.Equals(m.ReturnType, m.TypeParameters[0]) &&
                    !ReflectionSymbols.IsObsolete(m) && MemberAccessorsGenerator.IsDispatch(m));
                if (peer == null || model.GetOperation(syntax, ct) is not IInvocationOperation call || call.Arguments.Length != 1) return default;
                var argument = call.Arguments[0].Value;
                var candidates = RuntimeTypeCandidates.Find(argument, model, ct).ToImmutableArray();
                if (candidates.IsEmpty) return default;
                return (Attribute: InterceptionEmitter.Attribute(model, syntax, ct), Target: target, Peer: peer, Candidates: candidates, Literal: argument is ITypeOfOperation);
            }).Where(static site => site.Attribute != null && site.Peer != null).Collect();
        context.RegisterSourceOutput(sites.Combine(owners.Combine(methods)).Combine(context.CompilationProvider), static (output, input) =>
        {
            var ((calls, observations), compilation) = input;
            if (calls.IsEmpty) return;
            var constructions = observations.Left.Concat(observations.Right.OfType<ISymbol>());
            var code = InterceptionEmitter.Begin("GenericDispatch");
            int count = 0;
            foreach (var call in calls)
            {
                bool closed = call.Literal && MemberAccessorsGenerator.DispatchArgument(call.Candidates[0], compilation);
                var candidates = call.Candidates.Concat(RuntimeModelDiscovery.Specializations(call.Candidates, constructions, compilation, output.CancellationToken))
                    .Distinct<ITypeSymbol>(SymbolEqualityComparer.Default);
                var types = candidates.Where(t => MemberAccessorsGenerator.DispatchArgument(t, compilation) &&
                    GenericConstraints.Accepts(call.Peer!.TypeParameters[0], t, compilation)).Take(9).ToArray();
                if (types.Length is 0 or > 8) continue;
                string owner = TypePlanEmitter.Name(call.Target.ContainingType);
                string receiver = call.Target.IsStatic ? owner : "receiver";
                string parameter = call.Target.IsStatic ? "" : $"this {owner} receiver, ";
                code.AppendLine(call.Attribute);
                foreach (string attribute in new[] { "RequiresDynamicCode", "RequiresUnreferencedCode" })
                    if (new[] { call.Target, call.Peer! }.Any(m => m.GetAttributes().Any(a =>
                        a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis." + attribute + "Attribute")))
                        code.AppendLine($"        [global::System.Diagnostics.CodeAnalysis.{attribute}(\"The target method requires runtime support.\")]");
                code.AppendLine($"        internal static object Invoke{count++}({parameter}global::System.Type argument) {{");
                foreach (var type in types)
                {
                    string name = TypePlanEmitter.Name(type);
                    string guard = closed ? "" : $"if (object.ReferenceEquals(argument, typeof({name}))) ";
                    code.AppendLine($"            {guard}return {receiver}.@{call.Target.Name}<{name}>()!;");
                }
                if (!closed) code.AppendLine($"            return {receiver}.@{call.Target.Name}(argument)!;");
                code.AppendLine("        }");
            }
            if (count != 0) output.AddSource("GeneratedGenericDispatchInterceptors.g.cs", code.AppendLine("    } }").ToString());
        });
    }
}
