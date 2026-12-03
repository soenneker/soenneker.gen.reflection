using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

[Generator]
public sealed class ArrayAccessInterceptorGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var enabled = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.SoennekerReflectionInterceptArrayAccess", out var value) &&
            string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));

        var calls = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax { Expression:
                MemberAccessExpressionSyntax { Name.Identifier.ValueText: "GetValue" or "SetValue" } or
                MemberBindingExpressionSyntax { Name.Identifier.ValueText: "GetValue" or "SetValue" } },
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static input => input.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var invocation = input.Left.Left;
                var model = input.Right.GetSemanticModel(invocation.SyntaxTree);
                if (model.GetOperation(invocation, ct) is not IInvocationOperation call ||
                    call.TargetMethod.ContainingType.SpecialType != SpecialType.System_Array)
                    return default;
                bool write = call.TargetMethod.Name == "SetValue";
                var indices = call.TargetMethod.Parameters.Skip(write ? 1 : 0).ToArray();
                bool packed = indices.Length == 1 && indices[0].Type is IArrayTypeSymbol;
                var indexType = packed ? ((IArrayTypeSymbol)indices[0].Type).ElementType : indices[0].Type;
                if (indexType.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_Int64))
                    return default;
                // A statically typed receiver only needs its own shape. Covariant writes and primitive array
                // equivalences still need an identity check before using the generated store.
                var receiver = call.Instance?.Type as IArrayTypeSymbol;
                if (receiver != null && (!ReflectionSymbols.CanName(receiver, input.Right) || !packed && receiver.Rank != indices.Length))
                    return default;
                return (Receiver: receiver, Write: write, Wide: indexType.SpecialType == SpecialType.System_Int64, Rank: packed ? 0 : indices.Length, Attribute: InterceptionEmitter.Attribute(model, invocation, ct));
            }).Where(static site => site.Attribute != null).Collect();

        var arrays = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is ArrayTypeSyntax or ImplicitArrayCreationExpressionSyntax or CollectionExpressionSyntax,
            static (ctx, _) => ctx.Node)
            .Combine(enabled).Where(static input => input.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var node = input.Left.Left;
                var info = input.Right.GetSemanticModel(node.SyntaxTree).GetTypeInfo(node, ct);
                var array = (info.Type ?? info.ConvertedType) as IArrayTypeSymbol;
                return array != null && (array.IsSZArray || array.Rank > 1) && ReflectionSymbols.CanName(array, input.Right) ? array : null;
            }).Where(static type => type != null).Collect();

        context.RegisterSourceOutput(calls.Combine(arrays), static (output, input) =>
        {
            if (input.Left.IsEmpty) return;
            var observed = input.Right.OfType<IArrayTypeSymbol>().Distinct<IArrayTypeSymbol>(SymbolEqualityComparer.Default).ToArray();
            var code = InterceptionEmitter.Begin("ArrayAccess");
            int methodIndex = 0;
            foreach (var group in input.Left.GroupBy(site => (site.Write, site.Wide, site.Rank, Receiver: site.Receiver == null ? null : TypePlanEmitter.Name(site.Receiver))))
            {
                var (write, wide, rank, receiver) = group.Key;
                var types = receiver != null ? new[] { group.First().Receiver! } : observed.Where(a => rank == 0 || a.Rank == rank).ToArray();
                if (types.Length == 0 && rank > 1) continue;
                foreach (var site in group)
                    code.AppendLine(site.Attribute);
                string name = write ? "SetValue" : "GetValue";
                bool packed = rank == 0;
                var indices = Enumerable.Range(0, rank).Select(i => "i" + i).ToArray();
                string integer = wide ? "long" : "int";
                string signature = packed ? $"params {integer}[] indices" : string.Join(", ", indices.Select(i => integer + " " + i));
                code.AppendLine($"        internal static {(write ? "void" : "object?")} {name}{methodIndex++}(this global::System.Array array, {(write ? "object? value, " : "")}{signature}) {{");
                string Guard(int dimensions)
                {
                    string guard = packed ? $"indices is {{ Length: {dimensions} }} && " : "";
                    if (wide)
                        for (int i = 0; i < dimensions; i++)
                            guard += (packed ? $"indices[{i}]" : indices[i]) + " is >= int.MinValue and <= int.MaxValue && ";
                    return guard;
                }
                string Offset(int i) => (wide ? "(int)" : "") + (packed ? $"indices[{i}]" : indices[i]);

                if (!write && rank <= 1)
                    code.AppendLine($"            if ({Guard(1)}array is object[] references) return references[{Offset(0)}];");
                if (write && rank <= 1)
                    code.AppendLine($"            if (value == null && {Guard(1)}array is object[] references) {{ references[{Offset(0)}] = null!; return; }}");
                foreach (var type in types)
                {
                    if (!write && type.IsSZArray && type.ElementType.IsReferenceType) continue;
                    string owner = TypePlanEmitter.Name(type);
                    string element = TypePlanEmitter.Name(type.ElementType);
                    string guard = Guard(type.Rank);
                    string offsets = string.Join(", ", Enumerable.Range(0, type.Rank).Select(Offset));
                    string slot = $"(({owner})array)[{offsets}]";
                    // The CLR permits casts between some primitive and enum array types. Identity keeps boxing and writes exact.
                    code.AppendLine($"            if ({guard}array.GetType() == typeof({owner})) {{");
                    if (write)
                    {
                        if (type.Rank != 1 || !type.ElementType.IsReferenceType)
                            code.AppendLine($"                if (value == null) {{ {slot} = default!; return; }}");
                        var test = type.ElementType is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
                            ? TypePlanEmitter.Name(nullable.TypeArguments[0]) : element;
                        code.AppendLine($"                if (value is {test} item) {{ {slot} = item; return; }}");
                    }
                    else code.AppendLine($"                return {slot};");
                    code.AppendLine("            }");
                }
                code.AppendLine($"            {(write ? "" : "return ")}array.{name}({(write ? "value, " : "")}{(packed ? "indices" : string.Join(", ", indices))});");
                code.AppendLine("        }");
            }
            code.AppendLine("    } }");
            output.AddSource("GeneratedArrayAccessInterceptors.g.cs", code.ToString());
        });
    }
}
