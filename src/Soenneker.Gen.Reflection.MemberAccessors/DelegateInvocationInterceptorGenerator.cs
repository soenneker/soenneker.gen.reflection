using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

[Generator]
public sealed class DelegateInvocationInterceptorGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var enabled = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.SoennekerReflectionInterceptDelegates", out var option) &&
            string.Equals(option, "true", StringComparison.OrdinalIgnoreCase));

        DelegateBindingInterceptors.Register(context, enabled);
        var calls = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax { Expression:
                MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DynamicInvoke" } or MemberBindingExpressionSyntax { Name.Identifier.ValueText: "DynamicInvoke" } },
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static input => input.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var node = input.Left.Left;
                var model = input.Right.GetSemanticModel(node.SyntaxTree);
                if (model.GetOperation(node, ct) is not IInvocationOperation call ||
                    call.TargetMethod.ContainingType.SpecialType != SpecialType.System_Delegate)
                    return default;
                var type = call.Instance?.Type as INamedTypeSymbol;
                string? body = type == null ? null : DelegateInvocationEmitter.Body(type, input.Right);
                if (type?.TypeKind == TypeKind.Delegate && body == null) return default;
                return (Name: body == null ? null : TypePlanEmitter.Name(type!), MetadataName: type?.MetadataName, Body: body, Attribute: InterceptionEmitter.Attribute(model, node, ct));
            }).Where(static site => site.Attribute != null).Collect();

        var candidates = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is VariableDeclarationSyntax or CastExpressionSyntax or TypeOfExpressionSyntax or DelegateDeclarationSyntax or ObjectCreationExpressionSyntax,
            static (ctx, _) => ctx.Node)
            .Combine(enabled).Where(static input => input.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var node = input.Left.Left;
                var model = input.Right.GetSemanticModel(node.SyntaxTree);
                var type = node switch
                {
                    DelegateDeclarationSyntax d => model.GetDeclaredSymbol(d, ct),
                    VariableDeclarationSyntax v => model.GetTypeInfo(v.Type, ct).Type as INamedTypeSymbol,
                    CastExpressionSyntax cast => model.GetTypeInfo(cast.Type, ct).Type as INamedTypeSymbol,
                    TypeOfExpressionSyntax literal => model.GetTypeInfo(literal.Type, ct).Type as INamedTypeSymbol,
                    _ => model.GetTypeInfo(node, ct).Type as INamedTypeSymbol
                };
                return type is { TypeKind: TypeKind.Delegate } && ReflectionSymbols.CanName(type, input.Right) ? type : null;
            }).Where(static type => type != null).Collect();

        context.RegisterSourceOutput(calls.Combine(candidates).Combine(context.CompilationProvider), static (output, input) =>
        {
            var (sites, types) = input.Left;
            if (sites.IsEmpty && types.IsEmpty) return;
            var code = InterceptionEmitter.Begin("DelegateCalls");
            var typed = sites.Where(s => s.Body != null).ToLookup(s => s.Name);
            var observed = types.OfType<INamedTypeSymbol>().Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                .Select(t => (Name: TypePlanEmitter.Name(t), MetadataName: (string?)t.MetadataName, Body: DelegateInvocationEmitter.Body(t, input.Right)));
            var known = sites.Where(s => s.Body != null).Select(s => (Name: s.Name!, s.MetadataName, s.Body))
                .Concat(observed).Where(c => c.Body != null).GroupBy(c => c.Name).Select(g => g.First()).ToArray();
            for (int i = 0; i < known.Length; i++)
            {
                var entry = known[i];
                if (!typed.Contains(entry.Name)) continue;
                foreach (var site in typed[entry.Name]) code.AppendLine(site.Attribute);
                code.AppendLine($"        internal static object? Invoke{i}(this global::System.Delegate callback, params object?[]? arguments) =>");
                code.AppendLine($"            global::Soenneker.Gen.Reflection.GeneratedPlans.TryDelegate{i}(callback, arguments, out var result) ? result : callback.DynamicInvoke(arguments);");
            }
            if (sites.Any(s => s.Body == null))
            {
                foreach (var site in sites.Where(s => s.Body == null)) code.AppendLine(site.Attribute);
                code.AppendLine("        internal static object? InvokeRuntime(this global::System.Delegate callback, params object?[]? arguments) {");
                code.AppendLine("            if (callback == null) throw new global::System.NullReferenceException();");
                if (known.Length == 0)
                    code.AppendLine("            return global::Soenneker.Gen.Reflection.GeneratedReflection.TryDynamicInvoke(callback, arguments, out var result) ? result : callback.DynamicInvoke(arguments); }");
                else
                    code.AppendLine("            return global::Soenneker.Gen.Reflection.GeneratedPlans.TryObservedDelegate(callback, arguments, out var result) ? result : callback.DynamicInvoke(arguments); }");
            }
            code.AppendLine("    } }");
            if (known.Length != 0)
            {
                code.AppendLine("namespace Soenneker.Gen.Reflection { internal static partial class GeneratedPlans {");
                code.AppendLine("        private static readonly global::System.Func<global::System.Type, GeneratedDelegateInvoker?> DelegateResolver = ResolveDelegate;");
                code.AppendLine("        static partial void GetDelegateInvokers(ref global::System.Func<global::System.Type, GeneratedDelegateInvoker?>? invokers) => invokers = DelegateResolver;");
                if (sites.Any(s => s.Body == null))
                {
                    code.AppendLine("        internal static bool TryObservedDelegate(global::System.Delegate callback, object?[]? arguments, out object? result) =>");
                    code.AppendLine("            ResolveDelegate(callback.GetType()) is { } invoke ? invoke(callback, arguments, out result) :");
                    code.AppendLine("            GeneratedReflection.TryDynamicInvokeFromOtherProviders(callback, arguments, DelegateResolver, out result);");
                }
                code.AppendLine("        private static GeneratedDelegateInvoker? ResolveDelegate(global::System.Type type) {");
                var buckets = known.Select((entry, index) => (entry, index)).GroupBy(c => c.entry.MetadataName).ToArray();
                bool byName = buckets.Length > 8;
                if (byName) code.AppendLine("            switch (type.Name) {");
                foreach (var bucket in buckets)
                {
                    if (byName) code.AppendLine($"            case {SymbolDisplay.FormatLiteral(bucket.Key!, true)}:");
                    foreach (var (entry, index) in bucket)
                        code.AppendLine($"            if (type == typeof({entry.Name})) return TryDelegate{index};");
                    if (byName) code.AppendLine("            break;");
                }
                if (byName) code.AppendLine("            }");
                code.AppendLine("            return null; }");
                for (int i = 0; i < known.Length; i++)
                {
                    code.AppendLine($"        internal static bool TryDelegate{i}(global::System.Delegate callback, object?[]? arguments, out object? result) {{");
                    code.AppendLine(known[i].Body);
                    code.AppendLine("        }");
                }
                code.AppendLine("    } }");
            }
            output.AddSource("GeneratedDelegateInvocationInterceptors.g.cs", code.ToString());
        });
    }
}
