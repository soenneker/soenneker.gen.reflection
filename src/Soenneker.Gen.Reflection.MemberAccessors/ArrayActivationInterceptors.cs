using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ArrayActivationInterceptors
{
    internal static void Register(IncrementalGeneratorInitializationContext context, IncrementalValueProvider<bool> enabled)
    {
        var calls = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "CreateInstance" } or SimpleNameSyntax { Identifier.ValueText: "CreateInstance" }
            },
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static item => item.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var invocation = input.Left.Left;
                var model = input.Right.GetSemanticModel(invocation.SyntaxTree);
                if (model.GetOperation(invocation, ct) is not IInvocationOperation call ||
                    call.TargetMethod.ContainingType.SpecialType != SpecialType.System_Array ||
                    call.TargetMethod.Parameters.Length < 2 ||
                    call.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is not { } operand)
                    return default;

                var types = RuntimeTypeCandidates.Find(operand, model, ct).Where(t =>
                    ReflectionSymbols.CanName(t, input.Right) && !t.IsRefLikeType && t.SpecialType != SpecialType.System_Void &&
                    t is not INamedTypeSymbol { IsStatic: true }).ToArray();
                if (types.Length == 0) return default;
                var parameters = call.TargetMethod.Parameters.Skip(1).ToArray();
                bool fixedRank = parameters.All(p => p.Type.SpecialType == SpecialType.System_Int32);
                bool bounds = !fixedRank && parameters.Length == 2;
                bool wide = parameters[0].Type is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Int64 };
                if (!fixedRank && parameters.Any(p => p.Type is not IArrayTypeSymbol
                    { ElementType.SpecialType: SpecialType.System_Int32 or SpecialType.System_Int64 })) return default;
                string signature = string.Join(", ", parameters.Select(p =>
                    (p.IsParams ? "params " : "") + TypePlanEmitter.Name(p.Type) + " " + p.Name));
                string arguments = string.Join(", ", parameters.Select(p => p.Name));
                bool literal = operand is ITypeOfOperation;
                int constantRank = fixedRank ? 0 : ConstantRank(call, bounds);
                bool fallback = !literal || !fixedRank && constantRank == 0;
                var body = new StringBuilder();
                foreach (var element in types)
                {
                    if (!literal) body.AppendLine($"            if (object.ReferenceEquals(elementType, typeof({TypePlanEmitter.Name(element)}))) {{");
                    if (fixedRank)
                    {
                        foreach (var p in parameters)
                            body.AppendLine($"                global::System.ArgumentOutOfRangeException.ThrowIfNegative({p.Name});");
                        body.AppendLine($"                return {ActivationEmitter.ArrayCreation(element, arguments)};");
                    }
                    else if (constantRank > 0)
                    {
                        string offsets = string.Join(", ", Enumerable.Range(0, constantRank).Select(i => (wide ? "(int)" : "") + $"lengths[{i}]"));
                        body.AppendLine($"                return {ActivationEmitter.ArrayCreation(element, offsets)};");
                    }
                    else EmitVariableRank(body, element, bounds, wide);
                    if (!literal) body.AppendLine("            }");
                }
                if (fallback) body.AppendLine($"            return global::System.Array.CreateInstance(elementType, {arguments});");
                return (Body: body.ToString(), Signature: signature, Fallback: fallback, Attribute: InterceptionEmitter.Attribute(model, invocation, ct));
            }).Where(static site => site.Attribute != null);

        context.RegisterSourceOutput(calls.Collect(), static (output, sites) =>
        {
            if (sites.IsEmpty) return;
            var code = InterceptionEmitter.Begin("ArrayActivation");
            int index = 0;
            foreach (var group in sites.GroupBy(s => (s.Body, s.Signature, s.Fallback)))
            {
                foreach (var site in group) code.AppendLine(site.Attribute);
                if (group.Key.Fallback)
                    code.AppendLine("        [global::System.Diagnostics.CodeAnalysis.RequiresDynamicCode(\"Unknown array shapes use runtime array creation.\")]");
                code.AppendLine($"        internal static global::System.Array Create{index++}(global::System.Type elementType, {group.Key.Signature}) {{");
                code.Append(group.Key.Body).AppendLine("        }");
            }
            code.AppendLine("    } }");
            output.AddSource("GeneratedArrayActivationInterceptors.g.cs", code.ToString());
        });
    }

    // Fresh array initializers cannot be mutated by another caller. With valid constants all dimensions can be emitted directly.
    private static int ConstantRank(IInvocationOperation call, bool bounds)
    {
        var lengths = Initializer(1);
        if (lengths is not { Length: >= 1 and <= 32 } ||
            lengths.Any(value => value.ConstantValue is not { HasValue: true, Value: int and >= 0 or long and >= 0 and <= int.MaxValue })) return 0;
        if (bounds)
        {
            var lower = Initializer(2);
            if (lower == null || lower.Length != lengths.Length || lower.Any(v => v.ConstantValue is not { HasValue: true, Value: 0 })) return 0;
        }
        return lengths.Length;

        IOperation[]? Initializer(int ordinal)
        {
            var value = call.Arguments.First(a => a.Parameter?.Ordinal == ordinal).Value;
            return value switch
            {
                IArrayCreationOperation { Initializer: { } init } => init.ElementValues.ToArray(),
                ICollectionExpressionOperation collection => collection.Elements.ToArray(),
                _ => null
            };
        }
    }

    private static void EmitVariableRank(StringBuilder body, ITypeSymbol element, bool bounds, bool wide)
    {
        body.AppendLine("                switch (lengths) {");
        for (int rank = 1; rank <= 4; rank++)
        {
            var dimensions = Enumerable.Range(0, rank).Select(i => "d" + rank + "_" + i).ToArray();
            string pattern = string.Join(", ", dimensions.Select(d => (wide ? ">= 0 and <= int.MaxValue" : ">= 0") + " and var " + d));
            string guard = bounds ? " when lowerBounds is [" + string.Join(", ", Enumerable.Repeat("0", rank)) + "]" : "";
            string lengths = string.Join(", ", dimensions.Select(d => wide ? "(int)" + d : d));
            body.AppendLine($"                case [{pattern}]{guard}: return {ActivationEmitter.ArrayCreation(element, lengths)};");
        }
        body.AppendLine("                }");
    }
}
