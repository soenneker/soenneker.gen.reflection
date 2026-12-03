using System;
using System.Linq;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

[Generator]
public sealed class ActivationInterceptorGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var enabled = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.SoennekerReflectionInterceptActivation", out var value) &&
            string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));

        ArrayActivationInterceptors.Register(context, enabled);
        ConstructorArgumentInterceptors.Register(context, enabled);
        var calls = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "CreateInstance" }
                    or SimpleNameSyntax { Identifier.ValueText: "CreateInstance" }
            },
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static item => item.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var invocation = input.Left.Left;
                var model = input.Right.GetSemanticModel(invocation.SyntaxTree);
                if (model.GetSymbolInfo(invocation, ct).Symbol is not IMethodSymbol method ||
                    method.ContainingType.ToDisplayString() != "System.Activator" ||
                    !SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, model.Compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly))
                    return default;

                bool typed = method.IsGenericMethod;
                INamedTypeSymbol? type = null;
                bool runtimeType = false;
                if (typed && method.TypeArguments.Length == 1 && method.Parameters.IsEmpty)
                    type = method.TypeArguments[0] as INamedTypeSymbol;
                else if (!typed && method.Parameters.Length == 1 && method.Parameters[0].Type.ToDisplayString() == "System.Type")
                {
                    if (invocation.ArgumentList.Arguments.FirstOrDefault()?.Expression is TypeOfExpressionSyntax literal)
                        type = model.GetTypeInfo(literal.Type, ct).Type as INamedTypeSymbol;
                    else
                        runtimeType = true;
                }
                else
                    return default;
                string? creation = type != null ? ActivationEmitter.Creation(type, model.Compilation) : null;
                if (!runtimeType && creation == null)
                    return default;

                var attribute = InterceptionEmitter.Attribute(model, invocation, ct);
                var returnType = typed ? method.ReturnType : type;
                var inferred = runtimeType ? RuntimeTypeCandidates.Find(model.GetOperation(invocation.ArgumentList.Arguments[0].Expression, ct), model, ct)
                    .OfType<INamedTypeSymbol>().Select(t => (Type: TypePlanEmitter.Name(t), ReturnType: TypePlanEmitter.AnnotatedName(t),
                        MetadataName: t.MetadataName, Creation: ActivationEmitter.Creation(t, model.Compilation)))
                    .Where(candidate => candidate.Creation != null).ToArray() : default;
                return (Inferred: inferred, Type: type == null ? null : TypePlanEmitter.Name(type),
                    ReturnType: returnType == null ? null : TypePlanEmitter.AnnotatedName(returnType),
                    MetadataName: type?.MetadataName, Creation: creation, Typed: typed, Attribute: attribute);
            }).Where(static site => site.Attribute != null);

        context.RegisterSourceOutput(calls.Collect(), static (output, sites) =>
        {
            if (sites.IsEmpty)
                return;
            var code = InterceptionEmitter.Begin("Activation");
            int index = 0;
            const string typeParameter = "[global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] global::System.Type type";
            var literalSites = sites.Where(s => s.Creation != null).ToLookup(s => (s.Type, s.ReturnType, s.MetadataName, s.Creation));
            var factories = literalSites.Select(g => g.Key).Concat(sites.Where(s => s.Inferred != null).SelectMany(s => s.Inferred!)
                .Select(t => (Type: (string?)t.Type, ReturnType: (string?)t.ReturnType, MetadataName: (string?)t.MetadataName, t.Creation))).Distinct().ToArray();
            foreach (var factory in factories)
            {
                foreach (var site in literalSites[factory].Where(s => s.Typed))
                    code.AppendLine(site.Attribute);
                code.AppendLine($"        internal static {factory.ReturnType} Create{index}()");
                code.AppendLine("        {");
                if (factory.Creation!.StartsWith("default(", StringComparison.Ordinal))
                    code.AppendLine($"            return {factory.Creation};");
                else
                {
                    code.AppendLine($"            try {{ return {factory.Creation}; }}");
                    code.AppendLine("            catch (global::System.Exception error) { throw new global::System.Reflection.TargetInvocationException(error); }");
                }
                code.AppendLine("        }");
                if (literalSites[factory].Any(s => !s.Typed))
                {
                    foreach (var site in literalSites[factory].Where(s => !s.Typed))
                        code.AppendLine(site.Attribute);
                    code.AppendLine($"        internal static object? Box{index}({typeParameter}) => Create{index}();");
                }
                index++;
            }
            if (sites.Any(s => s.Creation == null))
            {
                var ids = factories.Select((factory, id) => (factory.Type, id)).GroupBy(f => f.Type!)
                    .ToDictionary(g => g.Key, g => g.First().id);
                var runtimeSites = sites.Where(s => s.Creation == null).ToArray();
                foreach (var group in runtimeSites.Where(s => s.Inferred is { Length: > 0 and <= 8 }).GroupBy(s => string.Join("\n",
                    s.Inferred!.Select(t => $"            if (object.ReferenceEquals(type, typeof({t.Type}))) return Create{ids[t.Type]}();"))))
                {
                    foreach (var site in group) code.AppendLine(site.Attribute);
                    code.AppendLine($"        internal static object? CreateInferred{index++}({typeParameter}) {{");
                    code.AppendLine(group.Key);
                    code.AppendLine("            return CreateRuntime(type); }");
                }
                foreach (var site in runtimeSites.Where(s => s.Inferred is not { Length: > 0 and <= 8 })) code.AppendLine(site.Attribute);
                code.AppendLine($"        internal static object? CreateRuntime({typeParameter}) {{");
                // Only exact RuntimeType identities select a generated constructor. User Type subclasses reach the CLR.
                var sharedTypes = new HashSet<string?>(literalSites.Select(g => g.Key.Type), StringComparer.Ordinal);
                foreach (var site in runtimeSites)
                    if (site.Inferred is { Length: > 8 } many)
                        foreach (var candidate in many) sharedTypes.Add(candidate.Type);
                var known = factories.Select((f, i) => (Key: f, i)).Where(f => sharedTypes.Contains(f.Key.Type))
                    .GroupBy(f => f.Key.Type).Select(g => g.First()).ToArray();
                if (known.Length > 8)
                {
                    code.AppendLine("            if (type?.GetType() == typeof(object).GetType()) switch (type.Name) {");
                    foreach (var group in known.GroupBy(f => f.Key.MetadataName))
                    {
                        code.AppendLine($"            case {SymbolDisplay.FormatLiteral(group.Key!, true)}:");
                        foreach (var item in group)
                            code.AppendLine($"                if (object.ReferenceEquals(type, typeof({item.Key.Type}))) return Create{item.i}();");
                        code.AppendLine("                break;");
                    }
                    code.AppendLine("            }");
                }
                else
                    foreach (var item in known)
                        code.AppendLine($"            if (object.ReferenceEquals(type, typeof({item.Key.Type}))) return Create{item.i}();");
                code.AppendLine("            return global::Soenneker.Gen.Reflection.GeneratedReflection.TryActivate(type!, null, out var value) ? value : global::System.Activator.CreateInstance(type!); }");
            }
            code.AppendLine("    } }");
            output.AddSource("GeneratedActivationInterceptors.g.cs", code.ToString());
        });
    }
}
