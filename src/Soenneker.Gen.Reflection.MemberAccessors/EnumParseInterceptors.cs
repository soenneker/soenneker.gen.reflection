using System;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class EnumParseInterceptors
{
    internal static void Register(IncrementalGeneratorInitializationContext context, IncrementalValueProvider<bool> enabled)
    {
        var sites = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => node is InvocationExpressionSyntax
            { Expression: SimpleNameSyntax { Identifier.ValueText: "Parse" or "TryParse" } or
                MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Parse" or "TryParse" } },
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static site => site.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var syntax = input.Left.Left;
                var model = input.Right.GetSemanticModel(syntax.SyntaxTree);
                if (model.GetOperation(syntax, ct) is not IInvocationOperation call ||
                    !SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, input.Right.GetSpecialType(SpecialType.System_Enum)))
                    return default;
                var body = Body(call, model, ct);
                return (Body: body, Site: body == null ? null : InterceptionEmitter.Attribute(model, syntax, ct));
            }).Where(static site => site.Site != null).Collect();
        context.RegisterSourceOutput(sites, static (output, calls) =>
        {
            if (calls.IsEmpty) return;
            var code = InterceptionEmitter.Begin("EnumParsing");
            int index = 0;
            foreach (var group in calls.GroupBy(c => c.Body!))
            {
                foreach (var call in group) code.AppendLine(call.Site);
                code.Append("        internal static ").AppendLine(group.Key.Replace("$method", "Parse" + index++));
            }
            output.AddSource("GeneratedEnumParseInterceptors.g.cs", code.AppendLine("    } }").ToString());
        });
    }

    private static string? Body(IInvocationOperation call, SemanticModel model, CancellationToken ct)
    {
        var target = call.TargetMethod;
        bool generic = target.IsGenericMethod;
        bool tryParse = target.Name == "TryParse";
        var input = target.Parameters[generic ? 0 : 1].Type;
        bool text = input.SpecialType == SpecialType.System_String;
        if (!text && input.ToDisplayString() != "System.ReadOnlySpan<char>") return null;
        bool ignoreCase = target.Parameters.Any(p => p.Type.SpecialType == SpecialType.System_Boolean);
        var receiver = generic ? null : call.Arguments.First(a => a.Parameter!.Ordinal == 0).Value;
        var candidates = generic ? target.TypeArguments.AsEnumerable() : RuntimeTypeCandidates.Find(receiver, model, ct);
        var enums = candidates.OfType<INamedTypeSymbol>().Where(t => EnumQueryInterceptorGenerator.Supported(t, model.Compilation)).Take(9).ToArray();
        if (enums.Length is 0 or > 8) return null;

        string result = generic ? TypePlanEmitter.Name(enums[0]) : "object";
        string parameters = (generic ? "" : "global::System.Type enumType, ") +
            (text ? (tryParse ? "string?" : "string") : "global::System.ReadOnlySpan<char>") + " value" +
            (ignoreCase ? ", bool ignoreCase" : "") +
            (tryParse ? generic ? ", out " + result + " result" :
                ", [global::System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out object? result" : "");
        var body = new StringBuilder($"{(tryParse ? "bool" : result)} $method({parameters}) {{\n");
        bool emitted = false;
        foreach (var type in enums)
        {
            var fields = type.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).ToArray();
            if (fields.Length is 0 or > 128) continue;
            var names = fields.ToLookup(f => f.Name, StringComparer.OrdinalIgnoreCase);
            bool guard = !generic && receiver is not ITypeOfOperation;
            string owner = TypePlanEmitter.Name(type);
            if (guard) body.AppendLine($"            if (object.ReferenceEquals(enumType, typeof({owner}))) {{");
            body.AppendLine("            switch (value) {");
            foreach (var field in fields)
            {
                // Metadata can contain names that the CLR treats as numbers or composite flag inputs.
                if (!SyntaxFacts.IsValidIdentifier(field.Name) && SyntaxFacts.GetKeywordKind(field.Name) == SyntaxKind.None) continue;
                emitted = true;
                string bits = $"unchecked(({owner}){EnumEmitter.Bits(field.ConstantValue!)}UL)";
                bool ambiguous = ignoreCase && names[field.Name].Any(f => !Equals(f.ConstantValue, field.ConstantValue));
                body.AppendLine($"                case {SymbolDisplay.FormatLiteral(field.Name, true)}{(ambiguous ? " when !ignoreCase" : "")}: " +
                    (tryParse ? $"result = {bits}; return true;" : $"return {bits};"));
            }
            body.AppendLine("            }");
            if (guard) body.AppendLine("            }");
        }
        if (!emitted) return null;
        string arguments = (generic ? "" : "enumType, ") + "value" + (ignoreCase ? ", ignoreCase" : "") + (tryParse ? ", out result" : "");
        body.AppendLine($"            return global::System.Enum.{target.Name}{(generic ? "<" + result + ">" : "")}({arguments}); }}");
        return body.ToString();
    }
}
